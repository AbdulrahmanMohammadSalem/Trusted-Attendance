using CommunityToolkit.Maui.Extensions;
using System.Collections.ObjectModel;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Resources.Strings;
using Trusted_Attendance.User_Interface.Other_Components;
using Trusted_Attendance.User_Interface.Popups;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_JoinSession : ContentPage {
    private readonly BluetoothScannerService _bluetoothScannerService;
    private readonly LocalDbService _dbService;
    private readonly ObservableCollection<DiscoveredSessionFrontend> _discoveredSessions = [];
    private bool _popupShown = false;

	public Page_JoinSession(BluetoothScannerService bluetoothScannerService, LocalDbService dbService) {
        _bluetoothScannerService = bluetoothScannerService;
        _dbService = dbService;
        
        _bluetoothScannerService.DiscoveredSessionAdded += HandleSessionAdded;
        _bluetoothScannerService.DiscoveredSessionReplaced += HandleSessionReplaced;
        _bluetoothScannerService.DiscoveredSessionsRemoved += HandleSessionsRemoved;
        _bluetoothScannerService.DiscoveredSessionSignalStrengthChanged += HandleSignalStrengthChanged;
        _bluetoothScannerService.BluetoothStatusChanged += HandleBluetoothStatusChanged;
        
		InitializeComponent();

        lst_availableSessions.ItemsSource = _discoveredSessions;
        BindingContext = _discoveredSessions;
    }

    private async void HandleBluetoothStatusChanged(object sender, bool active) {
        if (active) {
            Shell.SetTitleColor(this, AppHelpers.AccentColor);
            lbl_title.TextColor = AppHelpers.MainTextColor;
            border_identityMark.BackgroundColor = AppHelpers.PageIdentityMarkBackgroundColor;
            identityIconTint.TintColor = AppHelpers.AccentColor;
            lbl_upperCaption.Text = AppStrings.scanning;

            await AppHelpers.MakeSnackbar(AppStrings.msg_scanningHasBeenResumed);
        }
        else {
            Shell.SetTitleColor(this, lbl_title.TextColor = identityIconTint.TintColor = AppHelpers.DangerTextColor);
            border_identityMark.BackgroundColor = AppHelpers.DangerBackgroundColor;
            _discoveredSessions.Clear();
            lbl_noSessionsAvailable.IsVisible = true;
            lbl_upperCaption.Text = AppStrings.stoppedScanning;

            await AppHelpers.MakeSnackbar(AppStrings.msg_scanningHasBeenStopped);
        }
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

        if (_popupShown) {
            _popupShown = false;
            return;
        }

        if (await _bluetoothScannerService.EnsurePermissionsAsync())
            await _bluetoothScannerService.InitiateAfterPermissionsAsync();
        else {
            _popupShown = true;
            await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.alert, AppStrings.msg_bluetoothAccessIsRequired, AppStrings.ok), AppHelpers.PopupOptions);
            await Shell.Current.GoToAsync("..");
        }
    }

    protected override async void OnNavigatingFrom(NavigatingFromEventArgs args) {
        base.OnNavigatingFrom(args);
        
        if (!_popupShown)
            await _bluetoothScannerService.TerminateAsync();
    }

    private async void HandleSessionsSelectionChanged(object sender, SelectionChangedEventArgs e) {
        var selectedSession = (DiscoveredSessionFrontend) lst_availableSessions.SelectedItem;

        if (selectedSession is null)
            return;

        lst_availableSessions.SelectedItem = null;

        if (!selectedSession.IsConnectable) {
            _popupShown = true;
            await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.forbidden, AppStrings.msg_alreadyConnectedToSession, AppStrings.ok), AppHelpers.PopupOptions);
            return;
        }

        if (await _bluetoothScannerService.ConnectWriteStudentNameDisconnectAsync(selectedSession.DeviceAddress)) {
            lbl_upperCaption.Text = AppStrings.joined;
            lbl_title.Text = selectedSession.SessionName;
            grd_availableSessions.IsVisible = false;
            btn_joinAnotherSession.IsVisible = true;

            await _bluetoothScannerService.TerminateAsync();
            await _dbService.SaveJoinedSessionAsync(GetJoinedSessionDto(selectedSession.SessionName));
        }
        else
            await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.cannotConnectToSession, AppStrings.msg_cannotConnectToSession, AppStrings.ok), AppHelpers.PopupOptions);
    }

    private static SessionDto GetJoinedSessionDto(string sessionName) => new() {
        CreationDate = DateTime.Now,
        CreationState = SessionDto.SessionCreationState.Joined,
        SessionName = sessionName,
        TerminationDate = null
    };

    private async void HandleBtnJoinAnotherSessionClicked(object sender, EventArgs e) {
        _discoveredSessions.Clear();
        lbl_upperCaption.Text = AppStrings.scanning;
        lbl_title.Text = AppStrings.msg_scanningForSessions;
        btn_joinAnotherSession.IsVisible = false;
        grd_availableSessions.IsVisible = true;

        await _bluetoothScannerService.InitiateAfterPermissionsAsync();
    }
}
