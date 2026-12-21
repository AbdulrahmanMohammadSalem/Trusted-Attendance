using System.Globalization;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.User_Interface.Value_Converters;

public sealed class StudentsTotalJoinedSessionsConverter : IValueConverter {
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => $"{AppStrings.prt_joined} {GetTheRest((ushort) value)}.";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();

    private static string GetTheRest(ushort numberOfSessions) {
        if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar")) {
            return numberOfSessions switch {
                1 => "جلسة واحدة فقط",
                2 => "جلستين اثنتين",
                >= 3 and <= 10 => $"{numberOfSessions} جلسات إجمالًا",
                _ => $"{numberOfSessions} جلسة إجمالًا"
            };
        }

        if (numberOfSessions == 1)
            return "only one session";

        return $"{numberOfSessions} sessions in total";
    }
}
