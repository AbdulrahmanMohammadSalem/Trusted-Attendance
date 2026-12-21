#nullable enable
using System.Collections.Concurrent;
using System.Diagnostics;
using Bluetooth.Abstractions.Broadcasting;
using Bluetooth.Abstractions.Broadcasting.Enums;
using Bluetooth.Abstractions.Broadcasting.EventArgs;
using Bluetooth.Abstractions.Broadcasting.Options;

namespace Trusted_Attendance.Models.Bluetooth_Models;

/// <summary>
/// Host side: advertises the session and serves it over GATT using <see cref="BlePayloadProtocol"/>.
/// Must be registered as a singleton (it owns the process-wide GATT server state).
/// </summary>
public sealed class BluetoothBroadcasterService : IAsyncDisposable {
    public event EventHandler<bool>? BluetoothStateChanged;
    public event EventHandler<string>? StudentIdentified;

    private sealed record SessionSnapshot(int SessionId, byte[][] NameChunks, ushort NameLength, uint NameChecksum);

    private readonly IBluetoothBroadcaster _broadcaster;
    private readonly IBluetoothStatus _bluetoothStatus;

    // Serialises Initiate / Terminate / Dispose / Bluetooth on-off handling. Always acquired with a plain WaitAsync().
    // (Not disposed on purpose: it owns no unmanaged resources and late callers must not hit an ObjectDisposedException.)
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);

    private readonly BroadcastingOptions _broadcastingOptions = new() {
        AdvertisedServiceUuids = [Globals.HostServiceGuid],
        IncludeDeviceName = false
    };

    // Identifies this host across sessions (stays the same for the lifetime of the service instance).
    private readonly int _hostId = Random.Shared.Next(int.MinValue, int.MaxValue);

    // ClientId (= remote device address) → registered in the current session.
    private readonly ConcurrentDictionary<string, byte> _joinedClients = new();
    // Per-client round-robin position inside the session-name chunks.
    private readonly ConcurrentDictionary<string, int> _nameCursors = new();
    // Per-client partially received student name.
    private readonly ConcurrentDictionary<string, BlePayloadProtocol.SequentialChunkAssembler> _pendingWrites = new();

    private IBluetoothLocalCharacteristic? _studentNameChar, _sessionInfoChar, _sessionNameChunkChar;
    private volatile SessionSnapshot? _session;
    private volatile bool _running, _disposed;
    private int _lastSessionId;

    public BluetoothBroadcasterService(IBluetoothBroadcaster broadcaster, IBluetoothStatus bluetoothStatus) {
        _broadcaster = broadcaster ?? throw new ArgumentNullException(nameof(broadcaster));
        _bluetoothStatus = bluetoothStatus ?? throw new ArgumentNullException(nameof(bluetoothStatus));

        _bluetoothStatus.StateChanged += HandleBluetoothStateChanged;
    }

    // ───────────────────────────── Lifecycle ─────────────────────────────

    public async Task<bool> InitiateAfterPermissionsAsync(string sessionName) {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionName);

        await _lifecycleLock.WaitAsync();

        try {
            ObjectDisposedException.ThrowIf(_disposed, this);

            _session = BuildSession(sessionName);
            _joinedClients.Clear();
            _nameCursors.Clear();
            _pendingWrites.Clear();

            await EnsureServicesAndCharacteristicsAsync();
            await _broadcaster.StartBroadcastingIfNeededAsync(_broadcastingOptions);

            _running = true;
            return true;
        }
        catch {
            _running = false;

            try {
                await StopCoreAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Broadcaster] Cleanup after failed start also failed: {ex}");
            }

            throw;
        }
        finally {
            _lifecycleLock.Release();
        }
    }

    public async Task TerminateAsync() {
        _running = false;

        if (_disposed)
            return;

        await _lifecycleLock.WaitAsync();

        try {
            await StopCoreAsync();
        }
        catch (Exception ex) {
            // Terminating must never throw into UI code (it is called from back-button / close handlers).
            Debug.WriteLine($"[Broadcaster] Terminate failed: {ex}");
        }
        finally {
            _lifecycleLock.Release();
        }
    }

    public async ValueTask DisposeAsync() {
        if (_disposed)
            return;

        _bluetoothStatus.StateChanged -= HandleBluetoothStateChanged;
        _running = false;

        await _lifecycleLock.WaitAsync();

        try {
            if (_disposed)
                return;

            _disposed = true;

            try {
                await StopCoreAsync();
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Broadcaster] Stop during dispose failed: {ex}");
            }

            try {
                if (_broadcaster.HasService(Globals.HostServiceGuid))
                    await _broadcaster.RemoveServiceAsync(Globals.HostServiceGuid);
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Broadcaster] Removing the service failed: {ex}");
            }

            _studentNameChar = _sessionInfoChar = _sessionNameChunkChar = null;
        }
        finally {
            _lifecycleLock.Release();
        }
    }

    /// <summary>Caller must hold <see cref="_lifecycleLock"/>.</summary>
    private async Task StopCoreAsync() {
        UnsubscribeFromCharacteristicEvents();

        try {
            await _broadcaster.StopBroadcastingIfNeededAsync();
        }
        finally {
            _session = null;
            _joinedClients.Clear();
            _nameCursors.Clear();
            _pendingWrites.Clear();
        }
    }

    private async void HandleBluetoothStateChanged(object? sender, bool active) {
        // async void: everything inside is wrapped, an exception here would otherwise terminate the process.
        try {
            if (_disposed || !_running)
                return;

            await _lifecycleLock.WaitAsync();

            try {
                if (_disposed || !_running)
                    return;

                if (active)
                    await _broadcaster.StartBroadcastingIfNeededAsync(_broadcastingOptions);
                else
                    await _broadcaster.StopBroadcastingIfNeededAsync();
            }
            finally {
                _lifecycleLock.Release();
            }

            PostToMainThread(() => BluetoothStateChanged?.Invoke(this, active));
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Broadcaster] Handling Bluetooth state change failed: {ex}");
        }
    }

    // ───────────────────────────── GATT setup ─────────────────────────────

    private SessionSnapshot BuildSession(string sessionName) {
        var nameBytes = BlePayloadProtocol.EncodeText(sessionName, BlePayloadProtocol.MaxSessionNameBytes);

        if (nameBytes.Length == 0)
            throw new ArgumentException("The session name is empty.", nameof(sessionName));

        // A new id for every session so scanners can tell "same host, new session" apart; never repeat the previous one.
        int sessionId;
        do {
            sessionId = Random.Shared.Next(int.MinValue, int.MaxValue);
        } while (sessionId == _lastSessionId);

        _lastSessionId = sessionId;

        return new SessionSnapshot(
            sessionId,
            BlePayloadProtocol.Chunk(nameBytes),
            (ushort) nameBytes.Length,
            BlePayloadProtocol.Checksum(nameBytes));
    }

    /// <summary>Caller must hold <see cref="_lifecycleLock"/>.</summary>
    private async Task EnsureServicesAndCharacteristicsAsync() {
        var hostService = _broadcaster.GetServiceOrDefault(Globals.HostServiceGuid)
            ?? await _broadcaster.CreateServiceAsync(Globals.HostServiceGuid);

        _studentNameChar = hostService.GetCharacteristicOrDefault(Globals.StudentNameCharGuid)
            ?? await hostService.CreateCharacteristicAsync(
                Globals.StudentNameCharGuid,
                BluetoothCharacteristicProperties.Write,
                BluetoothCharacteristicPermissions.Write);

        _sessionInfoChar = hostService.GetCharacteristicOrDefault(Globals.SessionInfoCharGuid)
            ?? await hostService.CreateCharacteristicAsync(
                Globals.SessionInfoCharGuid,
                BluetoothCharacteristicProperties.Read,
                BluetoothCharacteristicPermissions.Read);

        _sessionNameChunkChar = hostService.GetCharacteristicOrDefault(Globals.SessionNameChunkCharGuid)
            ?? await hostService.CreateCharacteristicAsync(
                Globals.SessionNameChunkCharGuid,
                BluetoothCharacteristicProperties.Read,
                BluetoothCharacteristicPermissions.Read);

        var session = _session!;

        // Sane stored values; the read handlers below overwrite the response per request / per client.
        await _sessionInfoChar.UpdateValueAsync(
            BlePayloadProtocol.EncodeInfo(_hostId, session.SessionId, alreadyJoined: false, session.NameLength, session.NameChecksum),
            notifyClients: false);
        await _sessionNameChunkChar.UpdateValueAsync(session.NameChunks[0], notifyClients: false);

        UnsubscribeFromCharacteristicEvents();
        SubscribeToCharacteristicEvents();
    }

    private void SubscribeToCharacteristicEvents() {
        _studentNameChar!.WriteRequested += HandleStudentNameWriteRequested;
        _sessionInfoChar!.ReadRequested += HandleSessionInfoReadRequested;
        _sessionNameChunkChar!.ReadRequested += HandleSessionNameChunkReadRequested;
    }

    private void UnsubscribeFromCharacteristicEvents() {
        if (_studentNameChar is not null)
            _studentNameChar.WriteRequested -= HandleStudentNameWriteRequested;

        if (_sessionInfoChar is not null)
            _sessionInfoChar.ReadRequested -= HandleSessionInfoReadRequested;

        if (_sessionNameChunkChar is not null)
            _sessionNameChunkChar.ReadRequested -= HandleSessionNameChunkReadRequested;
    }

    // ───────────────────────────── Request handlers (synchronous on purpose) ─────────────────────────────
    // These run inside the library's native GATT callbacks. They are plain synchronous methods so that:
    //  * all state changes are complete before the library sends the ATT response, and
    //  * a thrown exception is turned by the library into an ATT error response (write) instead of being lost.

    private void HandleSessionInfoReadRequested(object? sender, CharacteristicReadRequestEventArgs e) {
        var session = _session;

        if (session is null)
            return;

        e.ResponseValue = BlePayloadProtocol.EncodeInfo(
            _hostId,
            session.SessionId,
            alreadyJoined: _joinedClients.ContainsKey(e.ClientId),
            session.NameLength,
            session.NameChecksum);
    }

    private void HandleSessionNameChunkReadRequested(object? sender, CharacteristicReadRequestEventArgs e) {
        var session = _session;

        if (session is null)
            return;

        var chunks = session.NameChunks;

        // Every read from the same client returns the next chunk; the scanner reads until it has seen all of them.
        // The library never tells us an ATT offset, so we never rely on one.
        var cursor = _nameCursors.AddOrUpdate(e.ClientId, 0, static (_, previous) => unchecked(previous + 1));

        e.ResponseValue = chunks[unchecked((uint) cursor) % (uint) chunks.Length];
    }

    private void HandleStudentNameWriteRequested(object? sender, CharacteristicWriteRequestEventArgs e) {
        // Raw chunks must never be stored as the characteristic value. NOTE: Accept = false does NOT make the library
        // answer with an error (it still answers "success"); only an exception does. We throw for real protocol
        // violations, and the scanner additionally verifies the outcome by re-reading the info record.
        e.Accept = false;

        if (!_running || _session is null)
            throw new InvalidOperationException("No session is currently running.");

        if (_joinedClients.ContainsKey(e.ClientId))
            return; // already registered: acknowledge silently, never register twice

        var assembler = _pendingWrites.GetOrAdd(e.ClientId, static _ => new BlePayloadProtocol.SequentialChunkAssembler(BlePayloadProtocol.MaxStudentNameBytes));

        try {
            byte[]? completed;

            lock (assembler)
                completed = assembler.Add(e.Value.Span);

            if (completed is null)
                return;

            _pendingWrites.TryRemove(e.ClientId, out _);

            var studentName = BlePayloadProtocol.DecodeText(completed).Trim();

            if (studentName.Length == 0)
                throw new InvalidDataException("The student name is empty.");

            // Register first, then notify the UI: a client that re-reads the info record right after its last write
            // (it does) must already see itself as joined.
            if (_joinedClients.TryAdd(e.ClientId, 0))
                PostToMainThread(() => StudentIdentified?.Invoke(this, studentName));
        }
        catch {
            _pendingWrites.TryRemove(e.ClientId, out _);
            throw;
        }
    }

    // ───────────────────────────── Permissions / helpers ─────────────────────────────

    public async Task<bool> EnsurePermissionsAsync() {
        if (await _broadcaster.HasBroadcasterPermissionsAsync())
            return true;

        try {
#if ANDROID
            await Platforms.Android.BluetoothConnectPermission.EnsureBluetoothPermissionAsync();

            if (await _broadcaster.HasBroadcasterPermissionsAsync())
                return true;
#endif
            await _broadcaster.RequestBroadcasterPermissionsAsync();
        }
        catch {
            return false;
        }

        return await _broadcaster.HasBroadcasterPermissionsAsync();
    }

    /// <summary>Always posts (never runs inline) so events reach the UI in the order they were raised; subscriber exceptions are contained.</summary>
    private static void PostToMainThread(Action action) =>
        MainThread.BeginInvokeOnMainThread(() => {
            try {
                action();
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Broadcaster] UI event handler failed: {ex}");
            }
        });
}
