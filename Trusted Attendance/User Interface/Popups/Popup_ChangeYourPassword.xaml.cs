using CommunityToolkit.Maui.Views;
using Trusted_Attendance.Models;
using Trusted_Attendance.Resources.Strings;
using Trusted_Attendance.User_Interface.Other_Components;

namespace Trusted_Attendance.User_Interface.Popups;

public partial class Popup_ChangeYourPassword : Popup {
	public Popup_ChangeYourPassword() {
		InitializeComponent();

        Opened += HandleOpenedEvent;
	}

    private void HandleOpenedEvent(object sender, EventArgs e) => txt_currentPassword.Focus();

    private async void HandleBtnCancelClicked(object sender, EventArgs e) => await CloseAsync();

    private async void HandleBtnConfirmClicked(object sender, EventArgs e) {
        string actualCurrentPassword = Preferences.Get(Globals.PasswordPreferenceKey, string.Empty);
        string newPassword = txt_newPassword.Text ?? string.Empty, confirmPassword = txt_confirmPassword.Text ?? string.Empty;

        if (!actualCurrentPassword.Equals(txt_currentPassword.Text ?? string.Empty)) {
            txt_currentPassword.HasError = true;
            await AppHelpers.MakeToastAsync(AppStrings.msg_currentPasswordIncorrect);
            return;
        }

        if (!confirmPassword.Equals(newPassword)) {
            txt_confirmPassword.HasError = true;
            await AppHelpers.MakeToastAsync(AppStrings.msg_confirmPasswordMustMatch);
            return;
        }

        Preferences.Set(Globals.PasswordPreferenceKey, txt_confirmPassword.Text);

        await CloseAsync();
    }
}
