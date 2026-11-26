using SQLite;

namespace Trusted_Attendance.Models.Database.Domain_Models;

[Table("Students")]
public class StudentDto {
    [PrimaryKey, AutoIncrement, Column(nameof(StudentId))]
    public ushort StudentId { get; set; }

    [Column(nameof(StudentName))]
    public string StudentName { get; set; }

    [Ignore]
    public ushort TotalJoinedSessions { get; set; }

    public override int GetHashCode() => StudentName.GetHashCode();

    public override bool Equals(object obj) => obj is StudentDto other && other.StudentName.Equals(StudentName);
}
