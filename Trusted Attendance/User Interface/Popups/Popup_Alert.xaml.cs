using CommunityToolkit.Maui.Views;

namespace Trusted_Attendance.User_Interface.Popups;

public partial class Popup_Alert : Popup<bool> {
	public Popup_Alert(string title = default, string message = default, string accept = default, string cancel = default) {
		InitializeComponent();

        if (title is not null) {
            lbl_title.IsVisible = true;
            lbl_title.Text = title;
        }

        if (message is not null) {
            lbl_message.IsVisible = true;
            lbl_message.Text = message;
        }

        if (accept is not null) {
            btn_accept.IsVisible = true;
            btn_accept.Text = accept;
        }

        if (cancel is not null) {
            btn_cancel.IsVisible = true;
            btn_cancel.Text = cancel;
        }

        if (btn_cancel.IsVisible && !btn_accept.IsVisible)
            grd_buttons.SetColumn(btn_cancel, 1);
	}

    private async void HandleBtnAcceptClicked(object sender, EventArgs e) => await CloseAsync(true);

    private async void HandleBtnCancelClicked(object sender, EventArgs e) => await CloseAsync(false);
}
