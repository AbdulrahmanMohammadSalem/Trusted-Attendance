using CommunityToolkit.Maui.Views;
using System.Text;
using Trusted_Attendance.Models;
using Trusted_Attendance.Resources.Strings;
using Trusted_Attendance.User_Interface.Other_Components;

namespace Trusted_Attendance.User_Interface.Popups;

public partial class Popup_ChangeYourName : Popup<string> {
	public Popup_ChangeYourName() {
		InitializeComponent();

        string savedName = Preferences.Get(Globals.StudentNamePreferencesKey, null);

        if (savedName is null) {
            btn_cancel.IsVisible = false;
            CanBeDismissedByTappingOutsideOfPopup = false;
        }
        else {
            txt_newName.Text = savedName;
            txt_newName.CursorPosition = savedName.Length;
        }

        Opened += HandleOpenedEvent;
	}

	private void HandleOpenedEvent(object sender, EventArgs e) => txt_newName.Focus();

    private async void HandleBtnCancelClicked(object sender, EventArgs e) => await CloseAsync(null);

    private async void HandleBtnConfirmClicked(object sender, EventArgs e) {
        var studentName = txt_newName.Text?.Trim() ?? string.Empty;
        txt_newName.Text = studentName;
        
        if (string.IsNullOrWhiteSpace(studentName)) {
            txt_newName.HasError = true;
            await AppHelpers.MakeToastAsync(AppStrings.msg_fieldIsRequired);
            return;
        }

        if (Encoding.UTF8.GetBytes(studentName).Length > 180) {
            txt_newName.HasError = true;
            await AppHelpers.MakeToastAsync(AppStrings.msg_nameIsTooLong);
            return;
        }

        Preferences.Set(Globals.StudentNamePreferencesKey, studentName);
        await CloseAsync(studentName);
    }
}
