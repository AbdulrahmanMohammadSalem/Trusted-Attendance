using SQLite;
using System.Globalization;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.Models.Database.Domain_Models;

[Table("Sessions")]
public class SessionDto {
    public enum SessionCreationState : byte {
        Hosted,
        Joined
    }

    [PrimaryKey, AutoIncrement, Column(nameof(SessionId))]
    public ushort SessionId { get; set; }

    [Column(nameof(SessionName))]
    public string SessionName { get; set; }

    [Column(nameof(CreationDate))]
    public DateTime CreationDate { get; set; }

    [Column(nameof(TerminationDate))]
    public DateTime? TerminationDate { get; set; }

    [Column(nameof(CreationState))]
    public SessionCreationState CreationState { get; set; }

    [Ignore]
    public ushort TotalJoinedStudents { get; set; }

    [Ignore]
    public string SessionDescription => GetDescription(null);

    private static string GetTotalStudentsCaption(ushort totalJoinedStudents) {
        if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar")) {
            if (totalJoinedStudents == 0)
                return "لم ينضم إليها أي طالب";

            return $"{AppStrings.prt_joinedBy} {totalJoinedStudents switch {
                1 => "طالب واحد فقط",
                2 => "طالبان اثنان",
                >= 3 and <= 10 => $"{totalJoinedStudents} طلاب",
                >= 11 and <= 99 => $"{totalJoinedStudents} طالبًا",
                _ => $"{totalJoinedStudents} طالب"
            }}";
        }

        if (totalJoinedStudents == 0)
            return "No students joined this session";

        return $"{AppStrings.prt_joinedBy} {(totalJoinedStudents > 1 ? $"{totalJoinedStudents} students" : "only one student")}";
    }

    public override int GetHashCode() => SessionId.GetHashCode();

    public override bool Equals(object obj) => obj is SessionDto other && other.SessionId == SessionId;

    public string GetDescription(DateTime? joiningTime) {
        if (CreationState == SessionCreationState.Hosted) {
            string result = string.Empty;

            if (joiningTime.HasValue)
                result += $"🕓 {AppStrings.joiningTime}: {joiningTime: hh:mm:ss tt}{Environment.NewLine}";
            
            return result + $"🗓️ {AppStrings.dateCreated}: {CreationDate:F}{Environment.NewLine}🗓️ {AppStrings.dateCompleted}: {TerminationDate:F}{Environment.NewLine}🔸{GetTotalStudentsCaption(TotalJoinedStudents)}.";
        }

        return $"🗓️ {AppStrings.dateJoined}: {CreationDate:F}.";
    }
}
