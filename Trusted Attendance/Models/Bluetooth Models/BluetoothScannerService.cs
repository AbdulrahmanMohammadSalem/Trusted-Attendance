using System.Diagnostics;
using System.Text;
using Bluetooth.Abstractions.Options;
using Bluetooth.Abstractions.Scanning;
using Bluetooth.Abstractions.Scanning.EventArgs;
using Bluetooth.Abstractions.Scanning.Exceptions;
using Bluetooth.Abstractions.Scanning.Options;

namespace Trusted_Attendance.Models.Bluetooth_Models;

public sealed class BluetoothScannerService : IAsyncDisposable {
    private readonly IBluetoothScanner _scanner;
    private readonly IBluetoothStatus _bluetoothStatus;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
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

    private IBluetoothRemoteDevice _connectedDevice;
    private bool _isListening, _disposed, _writingStudentName, _firstAd = true, _running;
    private byte _maxAdPriority = 0;
    private readonly HashSet<DiscoveredSessionBackend> _recordedSessions = [];
    private readonly Dictionary<string, byte> _handledAdvertisements = [];

    public BluetoothScannerService(IBluetoothScanner scanner, IBluetoothStatus bluetoothStatus) {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _bluetoothStatus = bluetoothStatus ?? throw new ArgumentNullException(nameof(bluetoothStatus));

        _scanner.AdvertisementFilter = ad => ad.ServicesGuids.Contains(Globals.HostServiceGuid);
        _bluetoothStatus.StateChanged += HandleBluetoothStatusChanged;
    }

    public event EventHandler<IEnumerable<int>> DiscoveredSessionsRemoved;
    public event EventHandler<DiscoveredSessionFrontend> DiscoveredSessionAdded;
    public event EventHandler<DiscoveredSessionReplacedEventArgs> DiscoveredSessionReplaced;
    public event EventHandler<DiscoveredSessionSignalStrengthChangedEventArgs> DiscoveredSessionSignalStrengthChanged;
    public event EventHandler<bool> BluetoothStatusChanged;

    public async Task<bool> InitiateAfterPermissionsAsync() {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _running = true;

        if (_lifecycleLock.CurrentCount > 0)
            await _lifecycleLock.WaitAsync();
        
        try {
            if (_scanner.IsStarting && !_scanner.IsRunning)
                await StopScanningCoreAsync();

            if (_isListening || _connectedDevice?.IsConnected == true)
                return true;

            try {
                await StartScanningCoreAsync();
                return true;
            }
            catch {
                UnsubscribeFromScannerEvents();
                _isListening = false;
                throw;
            }
        }
        finally {
            _lifecycleLock.Release();
        }
    }

    private async void HandleDevicesRemoved(object sender, DevicesRemovedEventArgs e) {
        if (e.Items.FirstOrDefault() is null)
            return;

        var removedAddresses = e.Items.Select(device => device.Id).ToHashSet();
        var removedSessions = _recordedSessions.Where(session => removedAddresses.Contains(session.DeviceAddress)).ToHashSet();

        _recordedSessions.ExceptWith(removedSessions);

        foreach (string address in removedAddresses)
            _handledAdvertisements.Remove(address);

        _maxAdPriority = _handledAdvertisements.Values.Count > 0 ? _handledAdvertisements.Values.Max() : (byte) 0;

        await ExecuteOnMainThreadAsync(() => DiscoveredSessionsRemoved?.Invoke(this, removedSessions.Select(session => session.SessionId)));
    }

    private async void HandleAdvertisementReceived(object sender, AdvertisementReceivedEventArgs e) {
        if (_firstAd) {
            _firstAd = false;
            return;
        }

        DisableAdvertisementHandling();
        
        if (_handledAdvertisements.TryGetValue(e.Advertisement.BluetoothAddress, out byte priority)) {
            if (priority < _maxAdPriority) {
                _handledAdvertisements[e.Advertisement.BluetoothAddress]++;

                EnableAdvertisementHandling();
                return;
            }

            _handledAdvertisements[e.Advertisement.BluetoothAddress] = 0;
            _maxAdPriority = _handledAdvertisements.Values.Count > 0 ? _handledAdvertisements.Values.Max() : (byte) 0;
        }
        else
            _handledAdvertisements.Add(e.Advertisement.BluetoothAddress, 0);

        IBluetoothRemoteDevice hostDevice = null;
        CancellationTokenSource cte = new();

        try {
            hostDevice = _scanner.GetDeviceOrDefault(e.Advertisement.BluetoothAddress);

            if (hostDevice is null)
                return;

            (int hostId, int sessionId) = await ConnectReadSessionAndHostIdAsync(hostDevice, cte.Token);

            if (_recordedSessions.Contains(sessionId)) { // Because we overrode GetHashCode to be based on SessionId
                await ExecuteOnMainThreadAsync(() => DiscoveredSessionSignalStrengthChanged?.Invoke(this, new(sessionId, e.Advertisement.SignalStrengthInDBm)));
                await ReleaseRemoteDeviceAsync(hostDevice);
                return;
            }

            var scannedDevice = _recordedSessions.FirstOrDefault(session => session.HostId == hostId);
            var sessionName = await ReadSessionNameDisconnectAsync(hostDevice, cte.Token);

            if (scannedDevice is not null) {
                var removedSession = scannedDevice.ToFrontend();

                scannedDevice.SessionId = sessionId;
                scannedDevice.SessionName = sessionName[..^1];
                scannedDevice.DeviceAddress = e.Advertisement.BluetoothAddress;
                scannedDevice.IsConnectable = sessionName[^1] == '1';
                scannedDevice.SignalStrengthInDmb = e.Advertisement.SignalStrengthInDBm;

                await ExecuteOnMainThreadAsync(() => DiscoveredSessionReplaced?.Invoke(this, new(removedSession, scannedDevice.ToFrontend())));
                return;
            }

            var newScannedDevice = new DiscoveredSessionBackend(sessionId, hostId, sessionName[..^1], e.Advertisement.BluetoothAddress, sessionName[^1] == '1', e.Advertisement.SignalStrengthInDBm);

            _recordedSessions.Add(newScannedDevice);
            await ExecuteOnMainThreadAsync(() => DiscoveredSessionAdded?.Invoke(this, newScannedDevice.ToFrontend()));
        }
        catch {
            cte.Cancel();
            await ReleaseRemoteDeviceAsync(hostDevice);
        }
        finally {
            if (!_writingStudentName)
                EnableAdvertisementHandling();
        }
    }

    private async Task<(int hostId, int sessionId)> ConnectReadSessionAndHostIdAsync(IBluetoothRemoteDevice device, CancellationToken ct) {
        _connectedDevice = device;

        SubscribeToDeviceEvents(device);
        
        await device.ConnectAsync(_connectionOptions, cancellationToken: ct);
        await device.ExploreServicesAsync(_serviceExplorationOptions, cancellationToken: ct);

        var hostService = device.GetServiceOrDefault(Globals.HostServiceGuid)
            ?? throw new Exception("Couldn't find the host identification service.");

        var hostIdChar = hostService.GetCharacteristicOrDefault(Globals.HostIdCharGuid)
            ?? throw new Exception("Couldn't find the host identification characteristic.");

        var sessionIdChar = hostService.GetCharacteristicOrDefault(Globals.SessionIdCharGuid)
            ?? throw new Exception("Couldn't find the session identification characteristic.");

        int hostId = BitConverter.ToInt32((await hostIdChar.ReadValueAsync(cancellationToken: ct)).Span);
        int sessionId = BitConverter.ToInt32((await sessionIdChar.ReadValueAsync(cancellationToken: ct)).Span);

        return (hostId, sessionId);
    }

    public async Task<bool> ConnectWriteStudentNameDisconnectAsync(string deviceAddress) {
        _writingStudentName = true;
        DisableAdvertisementHandling();

        bool GetRequestedDevice() {
            _connectedDevice = _scanner.GetDeviceOrDefault(deviceAddress);

            if (_connectedDevice is null) {
                EnableAdvertisementHandling();
                return false;
            }

            SubscribeToDeviceEvents(_connectedDevice);
            return true;
        }

        try {
            if (_connectedDevice is not null) {
                if (!_connectedDevice.Id.Equals(deviceAddress)) {
                    await ReleaseRemoteDeviceAsync(_connectedDevice);

                    if (!GetRequestedDevice())
                        return false;
                }
            } 
            else if (!GetRequestedDevice())
                return false;

            await _connectedDevice.ConnectIfNeededAsync(_connectionOptions);
            await _connectedDevice.ExploreServicesAsync(_serviceExplorationOptions);

            var hostService = _connectedDevice.GetServiceOrDefault(Globals.HostServiceGuid)
                ?? throw new Exception("Couldn't find the host identification service.");

            var stdNameChar = hostService.GetCharacteristicOrDefault(Globals.StudentNameCharGuid)
                ?? throw new Exception("Couldn't find the student name characteristic.");

            var studentName = Preferences.Get(Globals.StudentNamePreferencesKey, string.Empty);

            if (string.IsNullOrWhiteSpace(studentName))
                throw new Exception("Invalid empty student name.");

            var payload = Encoding.UTF8.GetBytes(studentName);

            if (payload.Length > 180)
                throw new InvalidOperationException("The student name is too long for a single BLE write.");

            await stdNameChar.WriteValueAsync(payload);

            return true;
        }
        catch (Exception ex) {
            Debug.WriteLine($"Exception Caught!!! {{{ex.Message}}}");
            _writingStudentName = false;
            EnableAdvertisementHandling();
            return false;
        }
        finally {
            await ReleaseRemoteDeviceAsync(_connectedDevice);
        }
    }

    private async Task<string> ReadSessionNameDisconnectAsync(IBluetoothRemoteDevice device, CancellationToken ct) {
        string sessionName = default;

        try {
            var hostService = device.GetServiceOrDefault(Globals.HostServiceGuid)
                ?? throw new Exception("Couldn't find the host identification service.");

            var sessionNameChar = hostService.GetCharacteristicOrDefault(Globals.SessionNameCharGuid)
                ?? throw new Exception("Couldn't find the session name characteristic.");

            var data = await sessionNameChar.ReadValueAsync(cancellationToken: ct);
            sessionName = Encoding.UTF8.GetString(data.Span);
        }
        finally {
            await ReleaseRemoteDeviceAsync(device);
        }

        return sessionName;
    }
    
    private async void HandleUnexpectedDisconnection(object sender, DeviceUnexpectedDisconnectionEventArgs e) {
        var device = sender as IBluetoothRemoteDevice;

        try {
            if (device is not null)
                await ReleaseRemoteDeviceAsync(device);
        }
        catch {
            // Swallow the exception
        }
    }

    private async Task ReleaseRemoteDeviceAsync(IBluetoothRemoteDevice device) {
        if (device is null)
            return;

        UnsubscribeFromDeviceEvents(device);

        try {
            await device.DisconnectIfNeededAsync();
        }
        finally {
            await device.DisposeAsync();

            if (ReferenceEquals(_connectedDevice, device))
                _connectedDevice = null;
        }
    }

    private async Task StopScanningCoreAsync() {
        UnsubscribeFromScannerEvents();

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

        _isListening = false;
    }

    private async Task StartScanningCoreAsync() {
        SubscribeToScannerEvents();

        if (!_scanner.IsRunning)
            await _scanner.StartScanningAsync(_scanningOptions);

        _isListening = true;
    }

    public async Task TerminateAsync() {
        _running = false;

        if (_disposed)
            return;

        if (_lifecycleLock.CurrentCount > 0)
            await _lifecycleLock.WaitAsync();

        try {
            await StopScanningCoreAsync();

            if (_connectedDevice is not null)
                await ReleaseRemoteDeviceAsync(_connectedDevice);

            await _scanner.ClearDevicesAsync();

            _recordedSessions.Clear();
            _handledAdvertisements.Clear();

            _firstAd = true;
            _writingStudentName = false;
            _maxAdPriority = 0;
        }
        finally {
            _lifecycleLock.Release();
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

    public async ValueTask DisposeAsync() {
        if (_disposed)
            return;

        await TerminateAsync();

        _disposed = true;
        _lifecycleLock.Dispose();
    }

    private void SubscribeToScannerEvents() {
        EnableAdvertisementHandling();

        _scanner.DevicesRemoved -= HandleDevicesRemoved;
        _scanner.DevicesRemoved += HandleDevicesRemoved;
    }

    private void UnsubscribeFromScannerEvents() {
        DisableAdvertisementHandling();
        _scanner.DevicesRemoved -= HandleDevicesRemoved;
    }

    private void EnableAdvertisementHandling() {
        _scanner.AdvertisementReceived -= HandleAdvertisementReceived;
        _scanner.AdvertisementReceived += HandleAdvertisementReceived;
    }

    private void DisableAdvertisementHandling() => _scanner.AdvertisementReceived -= HandleAdvertisementReceived;

    private void SubscribeToDeviceEvents(IBluetoothRemoteDevice device) {
        device.UnexpectedDisconnection -= HandleUnexpectedDisconnection;
        device.UnexpectedDisconnection += HandleUnexpectedDisconnection;
    }

    private void UnsubscribeFromDeviceEvents(IBluetoothRemoteDevice device) => device.UnexpectedDisconnection -= HandleUnexpectedDisconnection;


    private async void HandleBluetoothStatusChanged(object sender, bool active) {
        if (!_running)
            return;

        if (active) {
            await Task.Delay(1000);
            await InitiateAfterPermissionsAsync();
        }
        else {
            try {
                await TerminateAsync();
            }
            catch {
                // Swallow the exception
            }
            finally {
                _running = true;
            }
        }

        await ExecuteOnMainThreadAsync(() => BluetoothStatusChanged?.Invoke(this, active));
    }
    
    private static async Task ExecuteOnMainThreadAsync(Action action) {
        if (MainThread.IsMainThread)
            action();
        else
            await MainThread.InvokeOnMainThreadAsync(action);
    }
}
