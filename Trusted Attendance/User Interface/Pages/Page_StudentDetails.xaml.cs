using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.Database.Domain_Models;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_StudentDetails : ContentPage {
	private readonly StudentDto _studentInfo;
    private readonly LocalDbService _dbService;

    public Page_StudentDetails(StudentDto student, LocalDbService dbService) {
		InitializeComponent();

		_studentInfo = student;
        _dbService = dbService;

        lbl_studentName.Text = student.StudentName;
    }

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        var allSessions = (await _dbService.GetAllSessionsJoinedByAsync(_studentInfo.StudentId)).ToArray();
        
        lbl_noSessionsAvailable.IsVisible = allSessions.Length == 0;
        lst_joinedSessions.ItemsSource = allSessions;
    }
}
