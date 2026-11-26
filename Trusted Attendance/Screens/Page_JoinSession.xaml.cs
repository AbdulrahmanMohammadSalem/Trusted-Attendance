using System.Collections.ObjectModel;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.Screens;

public partial class Page_JoinSession : ContentPage {
    private readonly BluetoothScannerService _bluetoothScannerService;
    private readonly ObservableCollection<DiscoveredSessionFrontend> _discoveredSessions = [];

	public Page_JoinSession(BluetoothScannerService bluetoothScannerService) {
        _bluetoothScannerService = bluetoothScannerService;
        
        _bluetoothScannerService.DiscoveredSessionAdded += HandleSessionAdded;
        _bluetoothScannerService.DiscoveredSessionReplaced += HandleSessionReplaced;
        _bluetoothScannerService.DiscoveredSessionsRemoved += HandleSessionsRemoved;
        _bluetoothScannerService.DiscoveredSessionSignalStrengthChanged += HandleSignalStrengthChanged;
        
		InitializeComponent();

        lst_availableSessions.ItemsSource = _discoveredSessions;
        BindingContext = _discoveredSessions;
    }

    private void HandleSignalStrengthChanged(object sender, DiscoveredSessionSignalStrengthChangedEventArgs e) =>
        _discoveredSessions.First(session => session.SessionId == e.SessionId).SignalStrength = DiscoveredSessionBackend.SignalStrengthToString(e.NewValue);

    private void HandleSessionsRemoved(object sender, IEnumerable<int> removedSessionsIDs) {
        foreach (int sessionId in removedSessionsIDs)
            _discoveredSessions.Remove(sessionId);
        
        RefreshAfterSessionListChanged();
    }

    private void HandleSessionReplaced(object sender, DiscoveredSessionReplacedEventArgs e) {
        var updatedSession = _discoveredSessions.First(session => session.SessionId == e.OldValue.SessionId);

        updatedSession.SessionId = e.NewValue.SessionId;
        updatedSession.DeviceAddress = e.NewValue.DeviceAddress;
        updatedSession.SessionName = e.NewValue.SessionName;
        updatedSession.SignalStrength = e.NewValue.SignalStrength;
    }

    private void HandleSessionAdded(object sender, DiscoveredSessionFrontend session) {
        _discoveredSessions.Add(session);
        RefreshAfterSessionListChanged();
    }

    private void RefreshAfterSessionListChanged() {
        for (byte i = 0; i < _discoveredSessions.Count; i++)
            _discoveredSessions[i].Order = (byte) (i + 1);

        lbl_noSessionsAvailable.IsVisible = _discoveredSessions.Count == 0;
    }

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        await _bluetoothScannerService.InitiateAsync();
    }

    protected override async void OnNavigatingFrom(NavigatingFromEventArgs args) {
        base.OnNavigatingFrom(args);
        
        await _bluetoothScannerService.TerminateAsync();
    }

    private async void lst_availableSessions_SelectionChanged(object sender, SelectionChangedEventArgs e) {
        if (lst_availableSessions.SelectedItem is not DiscoveredSessionFrontend selectedSession)
            return;

        lst_availableSessions.SelectedItem = null;

        if (!selectedSession.IsConnectable) {
            await DisplayAlertAsync(AppStrings.forbidden, AppStrings.msg_alreadyConnectedToSession, AppStrings.ok);
            return;
        }

        if (await _bluetoothScannerService.ConnectWriteStudentNameDisconnectAsync(selectedSession.DeviceAddress)) {
            lbl_upperCaption.Text = AppStrings.joined;
            lbl_title.Text = selectedSession.SessionName;
            grd_availableSessions.IsVisible = false;
            await _bluetoothScannerService.TerminateAsync();
        }
        else
            await DisplayAlertAsync(AppStrings.cannotConnectToSession, AppStrings.msg_cannotConnectToSession, AppStrings.ok);
    }
}
