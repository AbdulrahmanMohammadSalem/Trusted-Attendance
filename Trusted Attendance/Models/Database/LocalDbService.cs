using SQLite;
using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Models.View_Models;

namespace Trusted_Attendance.Models.Database; 

public class LocalDbService {
    private const string DatabaseName = "TrustedAttendance_DB.db3";
    private readonly SQLiteAsyncConnection _connection;

    public LocalDbService() {
        _connection = new SQLiteAsyncConnection(Path.Combine(FileSystem.AppDataDirectory, DatabaseName));
        _connection.CreateTablesAsync<SessionDto, StudentDto, Session_Student>();
    }

    public async Task SaveCreatedSessionAsync(SessionDto session, Dictionary<StudentDto, DateTime> students) {
        var allStudents = await _connection.Table<StudentDto>().ToArrayAsync();
        var registeredStudents = allStudents.Intersect(students.Keys).ToArray();
        var unregisteredStudents = students.Keys.Except(registeredStudents).ToArray();
        
        await _connection.InsertAsync(session);
        await _connection.InsertAllAsync(unregisteredStudents);
        await _connection.InsertAllAsync(registeredStudents.Union(unregisteredStudents).Select(student => new Session_Student {
            SessionId = session.SessionId,
            StudentId = student.StudentId,
            JoiningDate = students[student]
        }));
    }

    public async Task<IReadOnlyList<CompoundSessionDto>> GetAllSessionsJoinedByAsync(ushort studentId) {
        var allSessions = (await GetAllCreatedSessionsAsync()).Select(ordered => ordered.Dto); // To have the total number of students joined each session
        var sss = await _connection.Table<Session_Student>().Where(ss => ss.StudentId == studentId).ToArrayAsync();

        ushort counter = 0;

        return [.. allSessions.Join(sss, session => session.SessionId, ss => ss.SessionId, (session, ss) => {
            counter++;
            return new CompoundSessionDto(counter, session, ss.JoiningDate);
        })];
    }

    public async Task<IReadOnlyList<OrderedDto<StudentDto>>> GetAllStudentsAsync() {
        var ss = await _connection.Table<Session_Student>().ToArrayAsync();
        var students = await _connection.Table<StudentDto>().ToArrayAsync();

        return [.. students.GroupJoin(ss, students => students.StudentId, ss => ss.StudentId, (student, sss) => {
            student.TotalJoinedSessions = (ushort) sss.Count();

            return student;
        }).Select((student, index) => new OrderedDto<StudentDto>((ushort) (index + 1), student))];
    }

    public async Task<IReadOnlyList<OrderedDto<SessionDto>>> GetAllCreatedSessionsAsync() {
        var createdSessions = await _connection.Table<SessionDto>().Where(session => session.CreationState == SessionDto.SessionCreationState.Hosted).ToArrayAsync();
        var ss = await _connection.Table<Session_Student>().ToArrayAsync();

        return [.. createdSessions.GroupJoin(ss, session => session.SessionId, ss => ss.SessionId, (session, sss) => {
            session.TotalJoinedStudents = (ushort) sss.Count();

            return session;
        }).Select((session, index) => new OrderedDto<SessionDto>((ushort) (index + 1), session))];
    }

    public async Task<IReadOnlyList<OrderedDto<SessionDto>>> GetAllJoinedSessionsAsync() => [.. (await _connection.Table<SessionDto>().Where(session => session.CreationState == SessionDto.SessionCreationState.Joined).ToArrayAsync()).Select((session, index) => new OrderedDto<SessionDto>((ushort) (index + 1), session))];

    public async Task<IReadOnlyList<SessionNameViewModel>> GetAllUniqueSessionName() => [.. (await _connection.Table<SessionDto>().ToArrayAsync()).DistinctBy(session => session.SessionName).Select((session, index) => new SessionNameViewModel((ushort) (index + 1), session.SessionName))];

    public async Task SaveJoinedSessionAsync(SessionDto session) => await _connection.InsertAsync(session);

    public async Task<IReadOnlyList<CompoundStudentDto>> GetAllJoinedStudentsAsync(ushort sessionId) {
        var sss = await _connection.Table<Session_Student>().Where(ss => ss.SessionId == sessionId).ToArrayAsync();
        var students = await _connection.Table<StudentDto>().ToArrayAsync();

        ushort counter = 0;

        return [.. students.Join(sss, student => student.StudentId, ss => ss.StudentId, (student, ss) => {
            counter++;
            return new CompoundStudentDto(counter, student, ss.JoiningDate);
        })];
    }
}
