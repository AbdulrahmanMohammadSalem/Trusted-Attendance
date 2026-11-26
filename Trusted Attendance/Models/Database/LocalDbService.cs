using SQLite;
using Trusted_Attendance.Models.Database.Domain_Models;

namespace Trusted_Attendance.Models.Database; 

public class LocalDbService {
    private const string DatabaseName = "TrustedAttendance_DB.db3";
    private readonly SQLiteAsyncConnection _connection;

    public LocalDbService() {
        _connection = new SQLiteAsyncConnection(Path.Combine(FileSystem.AppDataDirectory, DatabaseName));
        _connection.CreateTablesAsync<SessionDto, StudentDto, Session_Student>();
    }

    public async Task SaveSessionAsync(SessionDto session, StudentDto[] students) {
        if (students.Length == 0)
            return;

        var allStudents = await _connection.Table<StudentDto>().ToArrayAsync();
        var registeredStudents = allStudents.Intersect(students).ToArray();
        var unregisteredStudents = students.Except(registeredStudents).ToArray();

        await _connection.InsertAsync(session);
        await _connection.InsertAllAsync(unregisteredStudents);
        await _connection.InsertAllAsync(registeredStudents.Union(unregisteredStudents).Select(student => new Session_Student { SessionId = session.SessionId, StudentId = student.StudentId }));
    }

    public async Task<SessionDto[]> GetSessionsJoinedByAsync(int studentId) {
        var sessionIDs = (await _connection.Table<Session_Student>().Where(ss => ss.StudentId == studentId).ToArrayAsync()).Select(ss => ss.SessionId).ToHashSet();
        return await _connection.Table<SessionDto>().Where(session => sessionIDs.Contains(session.SessionId)).ToArrayAsync();
    }

    public async Task<StudentDto[]> GetAllStudentsAsync() {
        var ss = await _connection.Table<Session_Student>().ToArrayAsync();
        var students = await _connection.Table<StudentDto>().ToArrayAsync();

        return [.. students.GroupJoin(ss, students => students.StudentId, ss => ss.StudentId, (student, sss) => {
            student.TotalJoinedSessions = (ushort) sss.Count();

            return student;
        })];
    }

    public async Task<SessionDto[]> GetAllSessionsAsync() {
        return await _connection.Table<SessionDto>().ToArrayAsync();
    }
}
