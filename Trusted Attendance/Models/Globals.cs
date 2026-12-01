namespace Trusted_Attendance.Models;

internal static class Globals {
    internal static readonly Guid HostServiceGuid = Guid.Parse("0AEDD948-D3A5-4778-9479-446B45EFD615");
    internal static readonly Guid StudentNameCharGuid = Guid.Parse("91DD0A71-6A85-4CB1-A934-56B7D1520750");
    internal static readonly Guid SessionNameCharGuid = Guid.Parse("68155CB8-DAE7-4267-8636-2196BD12F703");
    internal static readonly Guid HostIdCharGuid = Guid.Parse("4E974527-9D37-481F-9B88-444E3CF72348");
    internal static readonly Guid SessionIdCharGuid = Guid.Parse("290C3E40-87EB-4177-974D-2851004B1F89");

    internal const string StudentNamePreferencesKey = "STD_NAME";
    internal const string LastOpenedSessionHistoryViewPreferenceKey = "LST_SSN_VU";
    internal const string PasswordPreferenceKey = "ADD_STD_PW";
}
