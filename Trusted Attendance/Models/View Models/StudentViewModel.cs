namespace Trusted_Attendance.Models;

public class StudentViewModel(string studentName, DateTime joiningTime) {
    public short Order { get; set; }
    public string StudentName { get; } = studentName;
    public DateTime JoiningTime { get; } = joiningTime;
}
