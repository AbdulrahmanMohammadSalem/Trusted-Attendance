using System.Globalization;

namespace Trusted_Attendance.User_Interface.Value_Converters;

internal class BooleanInverterConverter : IValueConverter {
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool boolean && !boolean;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
}
