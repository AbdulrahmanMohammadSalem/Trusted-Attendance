using CommunityToolkit.Maui.Views;
using Trusted_Attendance.Models;
using Trusted_Attendance.Resources.Strings;
using Trusted_Attendance.User_Interface.Other_Components;

namespace Trusted_Attendance.User_Interface.Popups;

public partial class Popup_AddStudent : Popup<string> {
    public Popup_AddStudent() {
        InitializeComponent();

        Opened += HandleOpenedEvent;
    }

    private void HandleOpenedEvent(object sender, EventArgs e) => txt_studentName.Focus();

    private async void HandleBtnConfirmClicked(object sender, EventArgs e) {
        string studentName = txt_studentName.Text?.Trim() ?? string.Empty;

        txt_studentName.Text = studentName;

        if (studentName.Equals(string.Empty)) {
            txt_studentName.HasError = true;
            await AppHelpers.MakeToastAsync(AppStrings.msg_fieldIsRequired);
            return;
        }

        string currentPassword = Preferences.Get(Globals.PasswordPreferenceKey, string.Empty);

        if (!currentPassword.Equals(txt_password.Text ?? string.Empty)) {
            txt_password.HasError = true;
            await AppHelpers.MakeToastAsync(AppStrings.msg_incorrectPassword);
            return;
        }

        await CloseAsync(studentName);
    }

    private async void HandleBtnCancelClicked(object sender, EventArgs e) => await CloseAsync(default);
}
