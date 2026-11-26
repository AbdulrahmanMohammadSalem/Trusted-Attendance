using System.Globalization;

namespace Trusted_Attendance.Models;

public sealed class ConnectabilityToColorConverter : IValueConverter {
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool isConnectable && isConnectable ? NormalTextColor : DangerTextColor;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();

    private static Color NormalTextColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["CollectionMainText_Dark"] : (Color) res["CollectionMainText_Light"];
        }
    }

    private static Color DangerTextColor {
        get {
            var res = Application.Current.Resources;
            return Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["DangerTextColor_Dark"] : (Color) res["DangerTextColor_Light"];
        }
    }
}

public sealed class CultureToFontSizeConverter : IValueConverter {
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => culture.TwoLetterISOLanguageName.Equals("ar") ? 13 : 11;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
}