using System.Globalization;

namespace Trusted_Attendance.User_Interface.Value_Converters;

public sealed class CultureToFontSizeConverter2 : IValueConverter {
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => culture.TwoLetterISOLanguageName.Equals("ar") ? 15 : 14;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
}
