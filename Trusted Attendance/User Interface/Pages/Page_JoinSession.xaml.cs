using CommunityToolkit.Maui.Extensions;
using System.Collections.ObjectModel;
using System.Diagnostics;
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
    private bool _popupShown = false, _joinInProgress = false, _leaving = false;

	public Page_JoinSession(BluetoothScannerService bluetoothScannerService, LocalDbService dbService) {
        _bluetoothScannerService = bluetoothScannerService;
        _dbService = dbService;

        AttachServiceEvents();
        
		InitializeComponent();

        lst_availableSessions.ItemsSource = _discoveredSessions;
        BindingContext = _discoveredSessions;
    }

    // The scanner is a singleton that outlives this page, so the page must unsubscribe when it is really left.
    private void AttachServiceEvents() {
        DetachServiceEvents();
        _bluetoothScannerService.DiscoveredSessionAdded += HandleSessionAdded;
        _bluetoothScannerService.DiscoveredSessionReplaced += HandleSessionReplaced;
        _bluetoothScannerService.DiscoveredSessionsRemoved += HandleSessionsRemoved;
        _bluetoothScannerService.DiscoveredSessionSignalStrengthChanged += HandleSignalStrengthChanged;
        _bluetoothScannerService.BluetoothStatusChanged += HandleBluetoothStatusChanged;
    }

    private void DetachServiceEvents() {
        _bluetoothScannerService.DiscoveredSessionAdded -= HandleSessionAdded;
        _bluetoothScannerService.DiscoveredSessionReplaced -= HandleSessionReplaced;
        _bluetoothScannerService.DiscoveredSessionsRemoved -= HandleSessionsRemoved;
        _bluetoothScannerService.DiscoveredSessionSignalStrengthChanged -= HandleSignalStrengthChanged;
        _bluetoothScannerService.BluetoothStatusChanged -= HandleBluetoothStatusChanged;
    }

    private async void HandleBluetoothStatusChanged(object sender, bool active) {
        try {
            if (active) {
                Shell.SetTitleColor(this, AppHelpers.AccentColor);
                lbl_title.TextColor = AppHelpers.MainTextColor;
                border_identityMark.BackgroundColor = AppHelpers.PageIdentityMarkBackgroundColor;
                identityIconTint.TintColor = AppHelpers.AccentColor;
                lbl_upperCaption.Text = AppStrings.scanning;

                await AppHelpers.MakeSnackbarAsync(AppStrings.msg_scanningHasBeenResumed);
            }
            else {
                Shell.SetTitleColor(this, lbl_title.TextColor = identityIconTint.TintColor = AppHelpers.DangerTextColor);
                border_identityMark.BackgroundColor = AppHelpers.DangerBackgroundColor;
                _discoveredSessions.Clear();
                lbl_noSessionsAvailable.IsVisible = true;
                lbl_upperCaption.Text = AppStrings.stoppedScanning;

                await AppHelpers.MakeSnackbarAsync(AppStrings.msg_scanningHasBeenStopped);
            }
        }
        catch (Exception ex) {
            Debug.WriteLine($"[JoinSession] Updating the Bluetooth status UI failed: {ex}");
        }
    }

    private void HandleSignalStrengthChanged(object sender, DiscoveredSessionSignalStrengthChangedEventArgs e) {
        // The session may already be gone (removed / replaced) by the time this event is delivered.
        var session = _discoveredSessions.FirstOrDefault(s => s.SessionId == e.SessionId);

        if (session is not null)
            session.SignalStrength = DiscoveredSessionBackend.SignalStrengthToString(e.NewValue);
    }

    private void HandleSessionsRemoved(object sender, IEnumerable<int> removedSessionsIDs) {
        foreach (int sessionId in removedSessionsIDs)
            _discoveredSessions.Remove(sessionId);
        
        RefreshAfterSessionListChanged();
    }

    private void HandleSessionReplaced(object sender, DiscoveredSessionReplacedEventArgs e) {
        var updatedSession = _discoveredSessions.FirstOrDefault(session => session.SessionId == e.OldValue.SessionId);

        if (updatedSession is null) {
            HandleSessionAdded(sender, e.NewValue);
            return;
        }

        updatedSession.SessionId = e.NewValue.SessionId;
        updatedSession.DeviceAddress = e.NewValue.DeviceAddress;
        updatedSession.SessionName = e.NewValue.SessionName;
        updatedSession.IsConnectable = e.NewValue.IsConnectable;
        updatedSession.SignalStrength = e.NewValue.SignalStrength;
    }

    private void HandleSessionAdded(object sender, DiscoveredSessionFrontend session) {
        if (_discoveredSessions.Any(existing => existing.SessionId == session.SessionId))
            return;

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

        await PerformOnNavigatedTo();
    }

    private async Task PerformOnNavigatedTo() {
        try {
            if (_popupShown) {
                _popupShown = false;
                return;
            }

            _leaving = false;
            AttachServiceEvents();

            if (await _bluetoothScannerService.EnsurePermissionsAsync()) {
                try {
                    await _bluetoothScannerService.InitiateAfterPermissionsAsync();
                    return;
                }
                catch (Exception ex) {
                    Debug.WriteLine($"[JoinSession] Starting the scan failed: {ex}");
                }
            }

            _popupShown = true;
            DetachServiceEvents();
            await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.alert, AppStrings.msg_bluetoothAccessIsRequired, AppStrings.ok), AppHelpers.PopupOptions);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex) {
            Debug.WriteLine($"[JoinSession] OnNavigatedTo failed: {ex}");
        }
    }

    protected override async void OnNavigatingFrom(NavigatingFromEventArgs args) {
        base.OnNavigatingFrom(args);

        await PerformOnNavigatedFrom();
    }

    private async Task PerformOnNavigatedFrom() {
        try {
            if (_popupShown)
                return;

            _leaving = true;
            DetachServiceEvents();
            await _bluetoothScannerService.TerminateAsync();
        }
        catch (Exception ex) {
            Debug.WriteLine($"[JoinSession] OnNavigatingFrom failed: {ex}");
        }
    }

    private async void HandleSessionsSelectionChanged(object sender, SelectionChangedEventArgs e) {
        try {
            if (lst_availableSessions.SelectedItem is not DiscoveredSessionFrontend selectedSession)
                return;

            lst_availableSessions.SelectedItem = null;

            if (_joinInProgress)
                return; // ignore taps while a join is running

            if (!selectedSession.IsConnectable) {
                _popupShown = true;
                await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.forbidden, AppStrings.msg_alreadyConnectedToSession, AppStrings.ok), AppHelpers.PopupOptions);
                return;
            }

            selectedSession.IsConnecting = _joinInProgress = true;

            try {
                var joined = await _bluetoothScannerService.ConnectWriteStudentNameDisconnectAsync(selectedSession.DeviceAddress);

                if (_leaving)
                    return; // the user left the page while the join was running; nothing to show or save

                if (joined) {
                    lbl_upperCaption.Text = AppStrings.joined;
                    lbl_title.Text = selectedSession.SessionName;
                    grd_availableSessions.IsVisible = false;
                    btn_joinAnotherSession.IsVisible = true;

                    await PerformOnNavigatedFrom();
                    await _dbService.SaveJoinedSessionAsync(GetJoinedSessionDto(selectedSession.SessionName));
                }
                else {
                    _popupShown = true;
                    await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.cannotConnectToSession, AppStrings.msg_cannotConnectToSession, AppStrings.ok), AppHelpers.PopupOptions);
                }
            }
            finally {
                _joinInProgress = false;
            }
        }
        catch (Exception ex) {
            Debug.WriteLine($"[JoinSession] Joining the session failed: {ex}");
        }
    }

    private static SessionDto GetJoinedSessionDto(string sessionName) => new() {
        CreationDate = DateTime.Now,
        CreationState = SessionDto.SessionCreationState.Joined,
        SessionName = sessionName,
        TerminationDate = null
    };

    private async void HandleBtnJoinAnotherSessionClicked(object sender, EventArgs e) {
        try {
            _discoveredSessions.Clear();
            lbl_upperCaption.Text = AppStrings.scanning;
            lbl_title.Text = AppStrings.msg_scanningForSessions;
            btn_joinAnotherSession.IsVisible = false;
            grd_availableSessions.IsVisible = true;

            await PerformOnNavigatedTo();
        }
        catch (Exception ex) {
            Debug.WriteLine($"[JoinSession] Restarting the scan failed: {ex}");
        }
    }
}
