using System.Globalization;

namespace Trusted_Attendance.User_Interface.Value_Converters;

public sealed class CultureToFontSizeConverter : IValueConverter {
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => culture.TwoLetterISOLanguageName.Equals("ar") ? 13 : 11;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
}
