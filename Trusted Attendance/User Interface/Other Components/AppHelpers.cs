using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Maui.Core;
using Microsoft.Maui.Controls.Shapes;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.User_Interface.Other_Components;

public static class AppHelpers {
    private static PopupOptions _popupOptions;
    private static SnackbarOptions _snackbarOptions;

    public static PopupOptions PopupOptions {
        get {
            if (_popupOptions is not null)
                return _popupOptions;

            _popupOptions = new PopupOptions {
                Shape = new RoundRectangle {
                    Stroke = BorderColor,
                    CornerRadius = 22
                }
            };

            return _popupOptions;
        }
    }

    public static SnackbarOptions SnackbarOptions {
        get {
            if (_snackbarOptions is not null)
                return _snackbarOptions;

            _snackbarOptions = new SnackbarOptions {
                BackgroundColor = BackgroundColor,
                CornerRadius = 22,
                TextColor = MainTextColor,
                ActionButtonTextColor = AccentColor
            };

            return _snackbarOptions;
        }
    }

    public static Color MainTextColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["MainText_Dark"] : (Color) res["MainText_Light"];
        }
    }

    public static Color BackgroundColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["Background_Dark"] : (Color) res["Background_Light"];
        }
    }

    public static Color BadgeColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["Badge_Dark"] : (Color) res["Badge_Light"];
        }
    }

    public static Color BadgeDotColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["BadgeDot_Dark"] : (Color) res["BadgeDot_Light"];
        }
    }

    public static Color BorderColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["Border_Dark"] : (Color) res["Border_Light"];
        }
    }

    public static Color DangerTextColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["DangerTextColor_Dark"] : (Color) res["DangerTextColor_Light"];
        }
    }

    public static Color DangerBackgroundColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["DangerBackground_Dark"] : (Color) res["DangerBackground_Light"];
        }
    }

    public static Color PageIdentityMarkBackgroundColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["IdentityMarkBackground_Dark"] : (Color) res["IdentityMarkBackground_Light"];
        }
    }

    public static Color AccentColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["Accent_Dark"] : (Color) res["Accent_Light"];
        }
    }

    public static Color BadgeTextColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["BadgeText_Dark"] : (Color) res["BadgeText_Light"];
        }
    }

    public static async Task MakeToastAsync(string message) => await Toast.Make(message).Show();

    public static async Task MakeSnackbarAsync(string message) => await Snackbar.Make(message, actionButtonText: AppStrings.ok, duration: TimeSpan.FromSeconds(4), visualOptions: SnackbarOptions).Show();
}
