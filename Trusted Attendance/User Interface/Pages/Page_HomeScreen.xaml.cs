using CommunityToolkit.Maui.Extensions;
using Trusted_Attendance.Models;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Resources.Strings;
using Trusted_Attendance.User_Interface.Other_Components;
using Trusted_Attendance.User_Interface.Popups;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_HomeScreen : ContentPage {
    private readonly IBluetoothStatus _bluetoothStatus;
    private readonly LocalDbService _localDbService;
    private bool _popupShown = false, _enforceSettingUpStudentName = false;

	public Page_HomeScreen(IBluetoothStatus bluetoothStatus, LocalDbService dbService) {
        _bluetoothStatus = bluetoothStatus;
        _localDbService = dbService;

		InitializeComponent();

        _enforceSettingUpStudentName = !Preferences.ContainsKey(Globals.StudentNamePreferencesKey);

        if (!_enforceSettingUpStudentName)
            btn_changeStudentName.IsEnabled = btn_changePassword.IsEnabled = btn_about.IsEnabled = grd_mainContent.IsEnabled = true;
	}

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        if (_popupShown) {
            _popupShown = false;
            return;
        }

        if (_enforceSettingUpStudentName) {
            _enforceSettingUpStudentName = false;
            _popupShown = true;
            lbl_studentName.Text = (await Shell.Current.ShowPopupAsync<string>(new Popup_ChangeYourName(), AppHelpers.PopupOptions)).Result;
            btn_changeStudentName.IsEnabled = btn_changePassword.IsEnabled = btn_about.IsEnabled = grd_mainContent.IsEnabled = true;
        }
    }

    protected override void OnAppearing() {
        base.OnAppearing();

        if (_popupShown)
            return;

        if (Preferences.ContainsKey(Globals.StudentNamePreferencesKey))
            lbl_studentName.Text = Preferences.Get(Globals.StudentNamePreferencesKey, AppStrings.unknown);
    }

    private async void HandleBtnChangeStudentNameClicked(object sender, EventArgs e) {
        _popupShown = true;
        await Shell.Current.ShowPopupAsync(new Popup_ChangeYourName(), AppHelpers.PopupOptions);
        lbl_studentName.Text = Preferences.Get(Globals.StudentNamePreferencesKey, AppStrings.unknown);
    }

    private async void HandleBtnCreateSessionClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync(nameof(Page_CreateSession));

    private async void HandleBtnJoinSessionClicked(object sender, EventArgs e) {
        if (!await _bluetoothStatus.IsEnabledAsync()) {
            _popupShown = true;
            await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.warning, AppStrings.msg_bluetoothDisabled_joining, AppStrings.ok), AppHelpers.PopupOptions);
        }
        else
            await Shell.Current.GoToAsync(nameof(Page_JoinSession));
    }

    private async void HandleBtnHistoryClicked(object sender, EventArgs e) => await Shell.Current.Navigation.PushModalAsync(new NavigationPage(new Page_ShowAllHistory(_localDbService)));

    private async void HandleBtnChangePasswordClicked(object sender, EventArgs e) {
        _popupShown = true;
        await Shell.Current.ShowPopupAsync(new Popup_ChangeYourPassword(), AppHelpers.PopupOptions); 
    }

    private async void HandleBtnAboutClicked(object sender, EventArgs e) => await Shell.Current.GoToAsync(nameof(Page_About));
}
