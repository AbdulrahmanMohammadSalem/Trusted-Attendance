using System.Globalization;
using Trusted_Attendance.User_Interface.Other_Components;

namespace Trusted_Attendance.User_Interface.Value_Converters;

public sealed class ConnectabilityToColorConverter : IValueConverter {
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is bool isConnectable && isConnectable ? AppHelpers.MainTextColor : AppHelpers.DangerTextColor;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
}