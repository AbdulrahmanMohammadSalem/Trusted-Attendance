using Trusted_Attendance.Models;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.Screens;

public partial class Page_HomeScreen() : ContentPage {
    private readonly IBluetoothStatus _bluetoothStatus;
    private readonly LocalDbService _localDbService;

	public Page_HomeScreen(IBluetoothStatus bluetoothStatus, LocalDbService dbService) : this() {
        _bluetoothStatus = bluetoothStatus;
        _localDbService = dbService;

		InitializeComponent();
	}

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        if (!Preferences.ContainsKey(Globals.StudentNamePreferencesKey))
            await HandleChangeStudentName(firstTime: true);
    }

    protected override void OnAppearing() {
        base.OnAppearing();

        if (Preferences.ContainsKey(Globals.StudentNamePreferencesKey))
            lbl_studentName.Text = Preferences.Get(Globals.StudentNamePreferencesKey, AppStrings.unknown);
    }

    private async void HandleBtnChangeStudentNameClicked(object sender, EventArgs e) => await HandleChangeStudentName(firstTime: false);

    private async Task HandleChangeStudentName(bool firstTime) {
        string _userInput;

        while (true) {
            _userInput = await AskUserForStudentNameAsync(firstTime);

            if (_userInput is null) {
                if (firstTime)
                    continue;

                return;
            }

            _userInput = _userInput.Trim();

            if (_userInput.Equals(string.Empty)) {
                if (firstTime)
                    await DisplayAlertAsync(AppStrings.error, AppStrings.msg_fieldIsRequired, AppStrings.tryAgain);
                else if (!await DisplayAlertAsync(AppStrings.error, AppStrings.msg_fieldIsRequired, AppStrings.tryAgain, AppStrings.cancel))
                    return;
            }
            else break;
        }

        Preferences.Set(Globals.StudentNamePreferencesKey, lbl_studentName.Text = _userInput);
    }

    private async Task<string> AskUserForStudentNameAsync(bool firstTime) => await DisplayPromptAsync(
            title: AppStrings.msg_configureYourName,
            message: AppStrings.msg_configureNamePrompt,
            accept: AppStrings.confirm,
            cancel: firstTime ? string.Empty : AppStrings.cancel,
            maxLength: 55,
            initialValue: firstTime ? string.Empty : lbl_studentName.Text);

    private async Task<string> AskUserForNewSessionNameAsync() => await DisplayPromptAsync(
            title: AppStrings.msg_enterSessionName,
            message: AppStrings.msg_createNewSessionPrompt,
            accept: AppStrings.confirm,
            cancel: AppStrings.cancel,
            maxLength: 255);

    private async void HandleBtnCreateSessionClicked(object sender, EventArgs e) {
        if (!await _bluetoothStatus.IsEnabledAsync()) {
            await DisplayAlertAsync(AppStrings.warning, AppStrings.msg_bluetoothDisabled_creating, AppStrings.ok);
            return;
        }

        string _userInput;

        while (true) {
            _userInput = await AskUserForNewSessionNameAsync();

            if (_userInput is null)
                return;

            _userInput = _userInput.Trim();

            if (_userInput.Equals(string.Empty)) {
                if (!await DisplayAlertAsync(AppStrings.error, AppStrings.msg_fieldIsRequired, AppStrings.tryAgain, AppStrings.cancel))
                    return;
            }
            else break;
        }
        
        await Shell.Current.GoToAsync($"{nameof(Page_NewSession)}?SessionName={_userInput}");
    }

    private async void HandleBtnJoinSessionClicked(object sender, EventArgs e) {
        if (!await _bluetoothStatus.IsEnabledAsync())
            await DisplayAlertAsync(AppStrings.warning, AppStrings.msg_bluetoothDisabled_joining, AppStrings.ok);
        else
            await Shell.Current.GoToAsync(nameof(Page_JoinSession));
    }

    private async void HandleBtnHistoryClicked(object sender, EventArgs e) => await Shell.Current.Navigation.PushModalAsync(new Page_ShowAllHistory(_localDbService));
}
