using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.Models.View_Models;

public record CompoundStudentDto(ushort Order, StudentDto StudentInfo, DateTime JoiningTime) {
    public string FormattedJoiningTime => $"🕓 {AppStrings.joiningTime}: {JoiningTime: hh:mm:ss tt}";
}
