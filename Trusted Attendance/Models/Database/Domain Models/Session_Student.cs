using SQLite;

namespace Trusted_Attendance.Models.Database.Domain_Models;

[Table("Sessions_Students")]
public class Session_Student {
    [PrimaryKey, AutoIncrement, Column(nameof(RecordId))]
    public ushort RecordId { get; set; }

    [Column(nameof(SessionId))]
    public ushort SessionId { get; set; }

    [Column(nameof(StudentId))]
    public ushort StudentId { get; set; }

    [Column(nameof(JoiningDate))]
    public DateTime JoiningDate { get; set; }
}
