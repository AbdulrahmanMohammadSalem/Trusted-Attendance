#nullable enable
using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using Bluetooth.Abstractions.Options;
using Bluetooth.Abstractions.Scanning;
using Bluetooth.Abstractions.Scanning.EventArgs;
using Bluetooth.Abstractions.Scanning.Exceptions;
using Bluetooth.Abstractions.Scanning.Options;

namespace Trusted_Attendance.Models.Bluetooth_Models;

/// <summary>
/// Joiner side: finds hosts, resolves their session (id, name, "already joined" flag) and registers the student.
/// Must be registered as a singleton.
///
/// Concurrency model:
///  * Advertisement callbacks are cheap, synchronous and never touch the radio; they only update state and enqueue an address.
///  * ONE worker resolves ONE device at a time (connect → discover → read → disconnect → dispose). A device is resolved
///    once when first seen and then at most every <see cref="RefreshInterval"/>; failures back off exponentially.
///  * A join takes priority: it cancels the running resolution and uses the same gate, so no two operations ever share a device.
///  * Every operation has a timeout, and every native device is always disconnected + disposed in a finally block
///    (on Android this is the only thing that closes the underlying BluetoothGatt client).
/// </summary>
public sealed class BluetoothScannerService : IAsyncDisposable {
    private static readonly TimeSpan ResolveTimeout = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(60);
    private const int MaxCooldownSeconds = 15;

    private sealed class SessionEntry(DiscoveredSessionBackend session, DateTime resolvedAtUtc, string signalLabel) {
        public DiscoveredSessionBackend Session { get; set; } = session;
        public DateTime ResolvedAtUtc { get; set; } = resolvedAtUtc;
        public string SignalLabel { get; set; } = signalLabel;
    }

    private readonly IBluetoothScanner _scanner;
    private readonly IBluetoothStatus _bluetoothStatus;

    private readonly SemaphoreSlim _lifecycleLock = new(1, 1); // Initiate / Terminate / Bluetooth on-off
    private readonly SemaphoreSlim _deviceGate = new(1, 1);    // one GATT operation (resolve OR join) at a time

    private readonly ConnectionOptions _connectionOptions = new() {
        ConnectionRetry = new RetryOptions {
            MaxRetries = 30,
            DelayBetweenRetries = TimeSpan.FromMilliseconds(500)
        }
    };
    private readonly ScanningOptions _scanningOptions = new() {
        ScanMode = BluetoothScanMode.LowLatency,
        IgnoreDuplicateAdvertisements = true,
        IgnoreNamelessAdvertisements = false,
        AdvertisementFilter = ad => ad.ServicesGuids.Contains(Globals.HostServiceGuid),
        DeviceDisappearTimeout = TimeSpan.FromSeconds(5),
        DeviceDisappearanceBehavior = BluetoothDeviceDisappearanceBehavior.RemoveFromList
    };
    private readonly ServiceExplorationOptions _serviceExplorationOptions = new() {
        Depth = ExplorationDepth.Characteristics,
        ServiceUuidFilter = uuid => uuid == Globals.HostServiceGuid
    };

    // All of the following is guarded by _stateLock.
    private readonly object _stateLock = new();
    private readonly Dictionary<string, SessionEntry> _sessions = [];                                 // by device address
    private readonly HashSet<string> _queued = [];                                                    // addresses waiting for / in resolution
    private readonly Dictionary<string, (int Failures, DateTime NextAttemptUtc)> _cooldowns = [];
    private readonly Dictionary<string, int> _lastRssi = [];
    private CancellationTokenSource? _scanCts;           // lives as long as one scanning run
    private CancellationTokenSource? _activeResolveCts;  // the resolution currently running (linked to _scanCts)
    private CancellationTokenSource? _joinCts;           // the join currently running
    private Channel<string>? _resolveChannel;
    private Task? _workerTask;

    private volatile bool _isListening, _running, _disposed;
    private int _joinPending;

    public BluetoothScannerService(IBluetoothScanner scanner, IBluetoothStatus bluetoothStatus) {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _bluetoothStatus = bluetoothStatus ?? throw new ArgumentNullException(nameof(bluetoothStatus));

        _scanner.AdvertisementFilter = ad => ad.ServicesGuids.Contains(Globals.HostServiceGuid);
        _bluetoothStatus.StateChanged += HandleBluetoothStatusChanged;
    }

    public event EventHandler<IEnumerable<int>>? DiscoveredSessionsRemoved;
    public event EventHandler<DiscoveredSessionFrontend>? DiscoveredSessionAdded;
    public event EventHandler<DiscoveredSessionReplacedEventArgs>? DiscoveredSessionReplaced;
    public event EventHandler<DiscoveredSessionSignalStrengthChangedEventArgs>? DiscoveredSessionSignalStrengthChanged;
    public event EventHandler<bool>? BluetoothStatusChanged;

    // ───────────────────────────── Lifecycle ─────────────────────────────

    public async Task<bool> InitiateAfterPermissionsAsync() {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_lifecycleLock.CurrentCount > 0)
            await _lifecycleLock.WaitAsync();

        try {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _running = true;

            if (_isListening)
                return true;

            // Recover from a scanner stuck in "starting" (kept from the previous implementation).
            if (_scanner.IsStarting && !_scanner.IsRunning)
                await StopCoreAsync();

            try {
                await StartCoreAsync();
                return true;
            }
            catch {
                try {
                    await StopCoreAsync();
                }
                catch (Exception ex) {
                    Debug.WriteLine($"[Scanner] Cleanup after failed start also failed: {ex}");
                }

                throw;
            }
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
            // Terminating must never throw into UI code (called from navigation handlers).
            Debug.WriteLine($"[Scanner] Terminate failed: {ex}");
        }
        finally {
            _lifecycleLock.Release();
        }
    }

    public async ValueTask DisposeAsync() {
        if (_disposed)
            return;

        _bluetoothStatus.StateChanged -= HandleBluetoothStatusChanged;

        await TerminateAsync();

        _disposed = true;
    }

    /// <summary>Caller must hold <see cref="_lifecycleLock"/>.</summary>
    private async Task StartCoreAsync() {
        ResetState();

        var scanCts = new CancellationTokenSource();
        var channel = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });

        lock (_stateLock) {
            _scanCts = scanCts;
            _resolveChannel = channel;
        }

        var worker = Task.Run(() => ResolveLoopAsync(channel.Reader, scanCts.Token));

        lock (_stateLock)
            _workerTask = worker;

        SubscribeToScannerEvents();

        if (!_scanner.IsRunning)
            await _scanner.StartScanningAsync(_scanningOptions);

        _isListening = true;
    }

    /// <summary>Caller must hold <see cref="_lifecycleLock"/>. Never touches <see cref="_running"/>.</summary>
    private async Task StopCoreAsync() {
        _isListening = false;
        UnsubscribeFromScannerEvents();

        CancellationTokenSource? scanCts, joinCts;
        Channel<string>? channel;
        Task? worker;

        lock (_stateLock) {
            scanCts = _scanCts;
            joinCts = _joinCts;
            channel = _resolveChannel;
            worker = _workerTask;
            _scanCts = null;
            _resolveChannel = null;
            _workerTask = null;
        }

        TryCancel(joinCts);
        TryCancel(scanCts); // also cancels the linked resolution that may be running
        channel?.Writer.TryComplete();

        if (worker is not null) {
            try {
                await worker.WaitAsync(TimeSpan.FromSeconds(10));
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Scanner] Resolve worker did not stop cleanly: {ex.Message}");
            }
        }

        // Make sure no resolve/join still owns a device before the scanner drops its device list.
        if (await _deviceGate.WaitAsync(TimeSpan.FromSeconds(10)))
            _deviceGate.Release();
        else
            Debug.WriteLine("[Scanner] A device operation is still running while stopping.");

        scanCts?.Dispose();

        try {
            if (_scanner.IsRunning) {
                for (var attempt = 1; attempt <= 3; attempt++) {
                    try {
                        await _scanner.StopScanningAsync();
                        break;
                    }
                    catch (ScannerFailedToStopException) when (attempt < 3) {
                        await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt));
                    }
                }
            }
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Stopping the scanner failed: {ex.Message}");
        }

        try {
            await _scanner.ClearDevicesAsync();
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Clearing the device list failed: {ex.Message}");
        }

        ResetState();
    }

    private void ResetState() {
        lock (_stateLock) {
            _sessions.Clear();
            _queued.Clear();
            _cooldowns.Clear();
            _lastRssi.Clear();
        }
    }

    private async void HandleBluetoothStatusChanged(object? sender, bool active) {
        // async void: everything inside is wrapped, an exception here would otherwise terminate the process.
        try {
            if (!_running || _disposed)
                return;

            if (active) {
                await Task.Delay(1000);

                if (!_running || _disposed)
                    return;

                await InitiateAfterPermissionsAsync();
            }
            else {
                await _lifecycleLock.WaitAsync();

                try {
                    await StopCoreAsync(); // keeps _running = true so scanning resumes when Bluetooth comes back
                }
                finally {
                    _lifecycleLock.Release();
                }
            }

            PostToMainThread(() => BluetoothStatusChanged?.Invoke(this, active));
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Handling Bluetooth status change failed: {ex}");
        }
    }

    private void SubscribeToScannerEvents() {
        _scanner.AdvertisementReceived -= HandleAdvertisementReceived;
        _scanner.AdvertisementReceived += HandleAdvertisementReceived;
        _scanner.DevicesRemoved -= HandleDevicesRemoved;
        _scanner.DevicesRemoved += HandleDevicesRemoved;
    }

    private void UnsubscribeFromScannerEvents() {
        _scanner.AdvertisementReceived -= HandleAdvertisementReceived;
        _scanner.DevicesRemoved -= HandleDevicesRemoved;
    }

    // ───────────────────────────── Scanner callbacks (cheap, synchronous) ─────────────────────────────

    private void HandleAdvertisementReceived(object? sender, AdvertisementReceivedEventArgs e) {
        try {
            if (!_isListening)
                return;

            var address = e.Advertisement.BluetoothAddress;
            var rssi = e.Advertisement.SignalStrengthInDBm;
            var now = DateTime.UtcNow;

            DiscoveredSessionSignalStrengthChangedEventArgs? signalChange = null;
            var enqueue = false;
            Channel<string>? channel;

            lock (_stateLock) {
                channel = _resolveChannel;
                _lastRssi[address] = rssi;

                if (_sessions.TryGetValue(address, out var entry)) {
                    entry.Session.SignalStrengthInDbm = rssi;

                    // The UI only shows a coarse label, so only raise an event when the label changes.
                    var label = DiscoveredSessionBackend.SignalStrengthToString(rssi);

                    if (label != entry.SignalLabel) {
                        entry.SignalLabel = label;
                        signalChange = new DiscoveredSessionSignalStrengthChangedEventArgs(entry.Session.SessionId, rssi);
                    }

                    enqueue = now - entry.ResolvedAtUtc >= RefreshInterval;
                }
                else
                    enqueue = true;

                if (enqueue)
                    enqueue = !_queued.Contains(address)
                        && (!_cooldowns.TryGetValue(address, out var cooldown) || now >= cooldown.NextAttemptUtc)
                        && _queued.Add(address);
            }

            if (signalChange is not null)
                PostToMainThread(() => DiscoveredSessionSignalStrengthChanged?.Invoke(this, signalChange));

            if (enqueue && channel is not null && !channel.Writer.TryWrite(address)) {
                lock (_stateLock)
                    _queued.Remove(address); // the channel was closed: scanning is stopping
            }
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Advertisement handling failed: {ex}");
        }
    }

    private void HandleDevicesRemoved(object? sender, DevicesRemovedEventArgs e) {
        try {
            var removedSessionIds = new List<int>();

            lock (_stateLock) {
                foreach (var device in e.Items) {
                    var address = device.Id;

                    if (_sessions.Remove(address, out var entry))
                        removedSessionIds.Add(entry.Session.SessionId);

                    _cooldowns.Remove(address);
                    _lastRssi.Remove(address);
                }
            }

            if (removedSessionIds.Count > 0)
                PostToMainThread(() => DiscoveredSessionsRemoved?.Invoke(this, removedSessionIds));
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Device removal handling failed: {ex}");
        }
    }

    // ───────────────────────────── Resolving sessions ─────────────────────────────

    private async Task ResolveLoopAsync(ChannelReader<string> reader, CancellationToken scanToken) {
        try {
            await foreach (var address in reader.ReadAllAsync(scanToken)) {
                try {
                    await ResolveAsync(address, scanToken);
                }
                catch (OperationCanceledException) when (scanToken.IsCancellationRequested) {
                    return;
                }
                catch (Exception ex) {
                    // ResolveAsync already contains its own failures; this is the last line of defence for the worker itself.
                    Debug.WriteLine($"[Scanner] Unexpected resolve failure for {address}: {ex}");
                    RecordFailure(address);
                }
                finally {
                    lock (_stateLock)
                        _queued.Remove(address);
                }
            }
        }
        catch (OperationCanceledException) {
            // scanning stopped
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Resolve worker crashed: {ex}");
        }
    }

    private async Task ResolveAsync(string address, CancellationToken scanToken) {
        await _deviceGate.WaitAsync(scanToken);

        try {
            if (Volatile.Read(ref _joinPending) > 0 || !_isListening)
                return; // a join goes first; the next advertisement queues this address again

            using var operationCts = CancellationTokenSource.CreateLinkedTokenSource(scanToken);
            operationCts.CancelAfter(ResolveTimeout);

            lock (_stateLock)
                _activeResolveCts = operationCts;

            IBluetoothRemoteDevice? device = null;

            try {
                device = _scanner.GetDeviceOrDefault(address);

                if (device is null)
                    return; // not (or no longer) known to the scanner; a later advertisement retries

                var (info, name) = await ReadSessionAsync(device, operationCts.Token);
                ApplyResolvedSession(address, info, name);
            }
            catch (OperationCanceledException) when (scanToken.IsCancellationRequested) {
                throw;
            }
            catch (OperationCanceledException) {
                // Cancelled either because a join needs the radio (not a failure) or because the timeout expired (a failure).
                if (Volatile.Read(ref _joinPending) == 0)
                    RecordFailure(address);
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Scanner] Resolving {address} failed: {ex.Message}");
                RecordFailure(address);
            }
            finally {
                lock (_stateLock) {
                    if (ReferenceEquals(_activeResolveCts, operationCts))
                        _activeResolveCts = null;
                }

                await ReleaseRemoteDeviceAsync(device);
            }
        }
        finally {
            _deviceGate.Release();
        }
    }

    private async Task<(BlePayloadProtocol.SessionInfo Info, string Name)> ReadSessionAsync(IBluetoothRemoteDevice device, CancellationToken ct) {
        await device.ConnectAsync(_connectionOptions, cancellationToken: ct);
        await device.ExploreServicesAsync(_serviceExplorationOptions, cancellationToken: ct);

        var service = device.GetServiceOrDefault(Globals.HostServiceGuid)
            ?? throw new InvalidOperationException("The host service was not found.");
        var infoChar = service.GetCharacteristicOrDefault(Globals.SessionInfoCharGuid)
            ?? throw new InvalidOperationException("The session info characteristic was not found.");
        var nameChunkChar = service.GetCharacteristicOrDefault(Globals.SessionNameChunkCharGuid)
            ?? throw new InvalidOperationException("The session name characteristic was not found.");

        var info = BlePayloadProtocol.DecodeInfo((await infoChar.ReadValueAsync(cancellationToken: ct)).Span);

        // A refresh of a session we already know needs no name read at all.
        string? knownName = null;

        lock (_stateLock) {
            if (_sessions.TryGetValue(device.Id, out var existing)
                && existing.Session.HostId == info.HostId
                && existing.Session.SessionId == info.SessionId)
                knownName = existing.Session.SessionName;
        }

        return (info, knownName ?? await ReadSessionNameAsync(nameChunkChar, info, ct));
    }

    /// <summary>
    /// Reads the session name chunk by chunk (the host serves them round-robin) and validates length, checksum and UTF-8.
    /// Throws instead of ever returning damaged text.
    /// </summary>
    private static async Task<string> ReadSessionNameAsync(IBluetoothRemoteCharacteristic chunkChar, BlePayloadProtocol.SessionInfo info, CancellationToken ct) {
        if (info.NameLength == 0 || info.NameLength > BlePayloadProtocol.MaxSessionNameBytes)
            throw new InvalidDataException($"Invalid session name length: {info.NameLength}.");

        var expectedChunks = BlePayloadProtocol.ExpectedChunkCount(info.NameLength);
        var collector = new BlePayloadProtocol.UnorderedChunkCollector(expectedChunks);
        var maxReads = expectedChunks * 3 + 2; // round-robin delivers every chunk within 'expectedChunks' reads; the rest is slack

        for (var read = 0; read < maxReads; read++) {
            var chunk = await chunkChar.ReadValueAsync(cancellationToken: ct);

            if (!collector.Add(chunk.Span))
                continue;

            var nameBytes = collector.Assemble();

            if (nameBytes.Length != info.NameLength || BlePayloadProtocol.Checksum(nameBytes) != info.NameChecksum)
                throw new InvalidDataException("The session name failed its integrity check (the host probably started a new session).");

            return BlePayloadProtocol.DecodeText(nameBytes);
        }

        throw new InvalidDataException("The session name could not be read completely.");
    }

    private void ApplyResolvedSession(string address, BlePayloadProtocol.SessionInfo info, string sessionName) {
        DiscoveredSessionFrontend? added = null;
        DiscoveredSessionReplacedEventArgs? replaced = null;

        lock (_stateLock) {
            if (!_isListening)
                return;

            var now = DateTime.UtcNow;
            var rssi = _lastRssi.GetValueOrDefault(address, -100);
            var connectable = !info.AlreadyJoined;

            _cooldowns.Remove(address);

            // Same address, or the same host under a different address (private-address rotation): update that entry in place.
            var existingKey = _sessions.ContainsKey(address)
                ? address
                : _sessions.FirstOrDefault(pair => pair.Value.Session.HostId == info.HostId).Key;

            var updated = new DiscoveredSessionBackend(info.SessionId, info.HostId, sessionName, address, connectable, rssi);

            if (existingKey is null) {
                _sessions[address] = new SessionEntry(updated, now, DiscoveredSessionBackend.SignalStrengthToString(rssi));
                added = updated.ToFrontend();
            }
            else {
                var entry = _sessions[existingKey];
                var old = entry.Session;

                entry.ResolvedAtUtc = now;

                if (existingKey == address
                    && old.SessionId == updated.SessionId
                    && old.SessionName == updated.SessionName
                    && old.IsConnectable == updated.IsConnectable)
                    return; // refresh found nothing new

                _sessions.Remove(existingKey);

                entry.Session = updated;
                entry.SignalLabel = DiscoveredSessionBackend.SignalStrengthToString(rssi);
                _sessions[address] = entry;

                replaced = new DiscoveredSessionReplacedEventArgs(old.ToFrontend(), updated.ToFrontend());
            }
        }

        if (added is not null)
            PostToMainThread(() => DiscoveredSessionAdded?.Invoke(this, added));
        else if (replaced is not null)
            PostToMainThread(() => DiscoveredSessionReplaced?.Invoke(this, replaced));
    }

    private void RecordFailure(string address) {
        lock (_stateLock) {
            _cooldowns.TryGetValue(address, out var current);

            var failures = current.Failures + 1;
            var delaySeconds = Math.Min(MaxCooldownSeconds, 2 << Math.Min(failures, 4)); // 4 s, 8 s, 15 s, 15 s ...

            _cooldowns[address] = (failures, DateTime.UtcNow.AddSeconds(delaySeconds));
        }
    }

    // ───────────────────────────── Joining ─────────────────────────────

    /// <summary>
    /// Registers this device's student name with the host. Returns <c>true</c> only if the host confirmed it
    /// (the info record is re-read after the last write and must report this device as joined).
    /// </summary>
    public async Task<bool> ConnectWriteStudentNameDisconnectAsync(string deviceAddress) {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var studentName = Preferences.Get(Globals.StudentNamePreferencesKey, string.Empty);

        if (string.IsNullOrWhiteSpace(studentName)) {
            Debug.WriteLine("[Scanner] Join aborted: the student name is empty.");
            return false;
        }

        var payload = Encoding.UTF8.GetBytes(studentName.Trim());

        if (payload.Length > BlePayloadProtocol.MaxStudentNameBytes) {
            Debug.WriteLine("[Scanner] Join aborted: the student name is too long.");
            return false;
        }

        Interlocked.Increment(ref _joinPending);

        try {
            lock (_stateLock)
                TryCancel(_activeResolveCts); // free the radio for the join

            using var joinCts = new CancellationTokenSource(JoinTimeout);

            lock (_stateLock)
                _joinCts = joinCts;

            var token = joinCts.Token;
            var gateTaken = false;
            IBluetoothRemoteDevice? device = null;

            try {
                await _deviceGate.WaitAsync(token);
                gateTaken = true;

                device = _scanner.GetDeviceOrDefault(deviceAddress);

                if (device is null)
                    return false;

                await device.ConnectAsync(_connectionOptions, cancellationToken: token);
                await device.ExploreServicesAsync(_serviceExplorationOptions, cancellationToken: token);

                var service = device.GetServiceOrDefault(Globals.HostServiceGuid)
                    ?? throw new InvalidOperationException("The host service was not found.");
                var infoChar = service.GetCharacteristicOrDefault(Globals.SessionInfoCharGuid)
                    ?? throw new InvalidOperationException("The session info characteristic was not found.");
                var studentNameChar = service.GetCharacteristicOrDefault(Globals.StudentNameCharGuid)
                    ?? throw new InvalidOperationException("The student name characteristic was not found.");

                var before = BlePayloadProtocol.DecodeInfo((await infoChar.ReadValueAsync(cancellationToken: token)).Span);

                if (before.AlreadyJoined)
                    return true; // the host already has this device registered (e.g. an earlier attempt whose confirmation was lost)

                foreach (var chunk in BlePayloadProtocol.Chunk(payload))
                    await studentNameChar.WriteValueAsync(chunk, cancellationToken: token);

                var after = BlePayloadProtocol.DecodeInfo((await infoChar.ReadValueAsync(cancellationToken: token)).Span);

                return after.AlreadyJoined;
            }
            catch (OperationCanceledException) {
                Debug.WriteLine("[Scanner] Join cancelled or timed out.");
                return false;
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Scanner] Join failed: {ex}");
                return false;
            }
            finally {
                lock (_stateLock) {
                    if (ReferenceEquals(_joinCts, joinCts))
                        _joinCts = null;
                }

                await ReleaseRemoteDeviceAsync(device);

                if (gateTaken)
                    _deviceGate.Release();
            }
        }
        finally {
            Interlocked.Decrement(ref _joinPending);
        }
    }

    // ───────────────────────────── Helpers ─────────────────────────────

    /// <summary>
    /// Disconnects and disposes a device used for one operation. On Android, BluetoothGatt.Close() only happens when the
    /// device is disposed, so skipping this would leak a GATT client slot per connection. Never throws.
    /// </summary>
    private static async Task ReleaseRemoteDeviceAsync(IBluetoothRemoteDevice? device) {
        if (device is null)
            return;

        try {
            await device.DisconnectIfNeededAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Disconnect failed: {ex.Message}");
        }

        try {
            await device.DisposeAsync();
        }
        catch (Exception ex) {
            Debug.WriteLine($"[Scanner] Dispose failed: {ex.Message}");
        }
    }

    private static void TryCancel(CancellationTokenSource? cts) {
        try {
            cts?.Cancel();
        }
        catch (ObjectDisposedException) {
            // already finished
        }
    }

    public async Task<bool> EnsurePermissionsAsync() {
        if (await _scanner.HasScannerPermissionsAsync())
            return true;

        try {
#if ANDROID
            await Platforms.Android.BluetoothConnectPermission.EnsureBluetoothPermissionAsync();

            if (await _scanner.HasScannerPermissionsAsync())
                return true;
#endif
            await _scanner.RequestScannerPermissionsAsync();
        }
        catch {
            return false;
        }

        return await _scanner.HasScannerPermissionsAsync();
    }

    /// <summary>Always posts (never runs inline) so events reach the UI in the order they were raised; subscriber exceptions are contained.</summary>
    private static void PostToMainThread(Action action) =>
        MainThread.BeginInvokeOnMainThread(() => {
            try {
                action();
            }
            catch (Exception ex) {
                Debug.WriteLine($"[Scanner] UI event handler failed: {ex}");
            }
        });
}
