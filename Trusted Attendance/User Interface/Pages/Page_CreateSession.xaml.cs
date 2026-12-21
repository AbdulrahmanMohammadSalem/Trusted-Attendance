using CommunityToolkit.Maui.Extensions;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.View_Models;
using Trusted_Attendance.Resources.Strings;
using Trusted_Attendance.User_Interface.Other_Components;
using Trusted_Attendance.User_Interface.Popups;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_CreateSession : ContentPage {
    private readonly LocalDbService _dbService;
    private readonly IBluetoothStatus _bluetoothStatus;
    private bool _popupShown = false;

    public Page_CreateSession(LocalDbService dbService, IBluetoothStatus bluetoothStatus) {
		InitializeComponent();
        
        _dbService = dbService;
        _bluetoothStatus = bluetoothStatus;
    }

    protected override void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        if (_popupShown) {
            _popupShown = false;
            return;
        }

        txt_enterSessionName.Focus();
    }

    protected override async void OnAppearing() {
        base.OnAppearing();

        if (_popupShown)
            return;

        var _lastSessions = await _dbService.GetAllUniqueSessionName();
        lst_lastSessions.ItemsSource = _lastSessions;
        lbl_noLastSessionsAvailable.IsVisible = !_lastSessions.Any();
    }

    private void HandleLastSessionsCollectionSelectionChanged(object sender, SelectionChangedEventArgs e) {
        var selectedSession = (SessionNameViewModel) lst_lastSessions.SelectedItem;

        if (selectedSession is null)
            return;

        lst_lastSessions.SelectedItem = null;
        txt_enterSessionName.Text = selectedSession.Name;
    }

    private async void HandleBtnCreateSessionClicked(object sender, EventArgs e) {
        string sessionName = txt_enterSessionName.Text?.Trim() ?? string.Empty;
        txt_enterSessionName.Text = sessionName;
        
        if (sessionName.Equals(string.Empty)) {
            txt_enterSessionName.HasError = true;
            await AppHelpers.MakeToastAsync(AppStrings.msg_fieldIsRequired);
        }
        else if (!await _bluetoothStatus.IsEnabledAsync()) {
            _popupShown = true;
            await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.warning, AppStrings.msg_bluetoothDisabled_creating, AppStrings.ok), AppHelpers.PopupOptions);
        }
        else 
            await Shell.Current.GoToAsync($"{nameof(Page_ActiveSession)}?SessionName={sessionName}");
    }
}
