using SQLite;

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
    public DateTime TerminationDate { get; set; }

    [Column(nameof(CreationState))]
    public SessionCreationState CreationState { get; set; }

    public override int GetHashCode() => SessionId.GetHashCode();

    public override bool Equals(object obj) => obj is SessionDto other && other.SessionId == SessionId;
}
