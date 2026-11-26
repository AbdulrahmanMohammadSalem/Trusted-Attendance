using System.Text;
using Bluetooth.Abstractions.Broadcasting;
using Bluetooth.Abstractions.Broadcasting.Enums;
using Bluetooth.Abstractions.Broadcasting.EventArgs;
using Bluetooth.Abstractions.Broadcasting.Options;

namespace Trusted_Attendance.Models.Bluetooth_Models;

public sealed class BluetoothBroadcasterService(IBluetoothBroadcaster broadcaster) : IAsyncDisposable {
    private readonly IBluetoothBroadcaster _broadcaster = broadcaster ?? throw new ArgumentNullException(nameof(broadcaster));
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);

    private IBluetoothLocalCharacteristic _studentNameChar, _sessionNameChar;
    private readonly HashSet<string> _connectedClients = [];
    private bool _disposed;
    private string _sessionName;
    private readonly int _hostId = Random.Shared.Next(int.MinValue, int.MaxValue); // Singleton

    public event EventHandler BluetoothPermissionDenied;
    public event EventHandler<string> StudentIdentified;

    public async Task<bool> InitiateAsync(string sessionName) {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _sessionName = sessionName;

        if (_lifecycleLock.CurrentCount > 0)
            await _lifecycleLock.WaitAsync();

        try {
            if (!await EnsurePermissionsAsync()) {
                BluetoothPermissionDenied?.Invoke(this, EventArgs.Empty);
                return false;
            }

            await EnsureServicesAndCharacteristicsAsync();
            await _broadcaster.StartBroadcastingIfNeededAsync(new BroadcastingOptions {
                AdvertisedServiceUuids = [Globals.HostServiceGuid],
                IncludeDeviceName = false
            });

            return true;
        }
        finally {
            _lifecycleLock.Release();
        }
    }

    private async Task EnsureServicesAndCharacteristicsAsync() {
        var _hostService = _broadcaster.GetServiceOrDefault(Globals.HostServiceGuid);
        _hostService ??= await _broadcaster.CreateServiceAsync(Globals.HostServiceGuid);

        _studentNameChar = _hostService.GetCharacteristicOrDefault(Globals.StudentNameCharGuid);
        _studentNameChar ??= await _hostService.CreateCharacteristicAsync(
            Globals.StudentNameCharGuid,
            BluetoothCharacteristicProperties.Write,
            BluetoothCharacteristicPermissions.Write
        );

        _sessionNameChar = _hostService.GetCharacteristicOrDefault(Globals.SessionNameCharGuid);
        _sessionNameChar ??= await _hostService.CreateCharacteristicAsync(
            Globals.SessionNameCharGuid,
            BluetoothCharacteristicProperties.Read,
            BluetoothCharacteristicPermissions.Read
        );

        var _hostIdChar = _hostService.GetCharacteristicOrDefault(Globals.HostIdCharGuid);
        _hostIdChar ??= await _hostService.CreateCharacteristicAsync(
            Globals.HostIdCharGuid,
            BluetoothCharacteristicProperties.Read,
            BluetoothCharacteristicPermissions.Read
        );

        var _sessionIdChar = _hostService.GetCharacteristicOrDefault(Globals.SessionIdCharGuid);
        _sessionIdChar ??= await _hostService.CreateCharacteristicAsync(
            Globals.SessionIdCharGuid,
            BluetoothCharacteristicProperties.Read,
            BluetoothCharacteristicPermissions.Read
        );

        await _sessionNameChar.UpdateValueAsync(new byte[] { 0x00 }, notifyClients: false);
        await _hostIdChar.UpdateValueAsync(BitConverter.GetBytes(_hostId), notifyClients: false);
        await _sessionIdChar.UpdateValueAsync(BitConverter.GetBytes(Random.Shared.Next(int.MinValue, int.MaxValue)), notifyClients: false);

        SubscribeToCharacteristicEvents();
    }

    private async void HandleStudentNameWriteRequested(object sender, CharacteristicWriteRequestEventArgs e) {
        if (_connectedClients.Contains(e.ClientId)) {
            e.Accept = false;
            return;
        }

        string studentName;

        try {
            studentName = Encoding.UTF8.GetString(e.Value.Span);
        }
        catch (DecoderFallbackException) {
            e.Accept = false;
            return;
        }

        // A BLE write is a single ATT payload. Keep the accepted payload small,
        // reject empty/oversized values, and avoid accepting malformed input.
        if (string.IsNullOrWhiteSpace(studentName) || Encoding.UTF8.GetByteCount(studentName) > 180) {
            e.Accept = false;
            return;
        }

        await ExecuteOnMainThreadAsync(() => StudentIdentified?.Invoke(this, studentName));

        _connectedClients.Add(e.ClientId);
    }

    private void HandleSessionNameReadRequested(object sender, CharacteristicReadRequestEventArgs e) => e.ResponseValue = Encoding.UTF8.GetBytes($"{_sessionName}{(_connectedClients.Contains(e.ClientId) ? '0' : '1')}");

    public async Task TerminateAsync() {
        if (_disposed)
            return;

        if (_lifecycleLock.CurrentCount > 0)
            await _lifecycleLock.WaitAsync();

        try {
            await _broadcaster.StopBroadcastingIfNeededAsync();

            UnsubscribeFromCharacteristicEvents();
            _connectedClients.Clear();
        }
        finally {
            _lifecycleLock.Release();
        }
    }

    private async Task RemoveHostServiceAndCharacteristics() {
        if (_disposed)
            return;

        UnsubscribeFromCharacteristicEvents();

        if (_broadcaster.HasService(Globals.HostServiceGuid))
            await _broadcaster.RemoveServiceAsync(Globals.HostServiceGuid);

        _studentNameChar = null;
    }

    private async Task<bool> EnsurePermissionsAsync() {
#if ANDROID
        await Platforms.Android.BluetoothConnectPermission.EnsureBluetoothPermissionAsync();
#endif

        if (await _broadcaster.HasBroadcasterPermissionsAsync())
            return true;

        await _broadcaster.RequestBroadcasterPermissionsAsync();


        return await _broadcaster.HasBroadcasterPermissionsAsync();
    }

    public async ValueTask DisposeAsync() {
        if (_disposed)
            return;

        if (_lifecycleLock.CurrentCount > 0)
            await _lifecycleLock.WaitAsync();

        try {
            if (_disposed)
                return;

            await _broadcaster.StopBroadcastingIfNeededAsync();
            await RemoveHostServiceAndCharacteristics();

            _studentNameChar?.WriteRequested -= HandleStudentNameWriteRequested;
            _disposed = true;
        }
        finally {
            _lifecycleLock.Release();
            _lifecycleLock.Dispose();
        }
    }

    private void SubscribeToCharacteristicEvents() {
        _studentNameChar.WriteRequested -= HandleStudentNameWriteRequested;
        _studentNameChar.WriteRequested += HandleStudentNameWriteRequested;

        _sessionNameChar.ReadRequested -= HandleSessionNameReadRequested;
        _sessionNameChar.ReadRequested += HandleSessionNameReadRequested;
    }

    private void UnsubscribeFromCharacteristicEvents() {
        _sessionNameChar.ReadRequested -= HandleSessionNameReadRequested;
        _sessionNameChar.ReadRequested -= HandleSessionNameReadRequested;
    }

    private static async Task ExecuteOnMainThreadAsync(Action action) {
        if (MainThread.IsMainThread)
            action();
        else
            await MainThread.InvokeOnMainThreadAsync(action);
    }
}
