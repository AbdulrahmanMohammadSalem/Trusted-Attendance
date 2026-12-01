using System.Globalization;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_SessionDetails : ContentPage {
    private readonly SessionDto _sessionInfo;
    private readonly LocalDbService _dbService;

    public Page_SessionDetails(SessionDto session, LocalDbService dbService) {
		InitializeComponent();

        _sessionInfo = session;
        _dbService = dbService;

        lbl_sessionName.Text = session.SessionName;
        lbl_dateCreated.Text = session.CreationDate.ToString("f");

        if (session.TerminationDate.HasValue)
            lbl_dateCompleted.Text = session.TerminationDate.Value.ToString("f");
        else
            lbl_dateCompleted_caption.IsVisible = lbl_dateCompleted.IsVisible = false;

        if (session.CreationState == SessionDto.SessionCreationState.Hosted) {
            lbl_dateCreated_caption.Text = AppStrings.dateCreated;
            border_badge.IsVisible = grd_joinedStudentsContent.IsVisible = true;
            lbl_totalJoinedStudents.Text = GetTotalJoinedStudentsString(session.TotalJoinedStudents);
        }
        else {
            lbl_dateCreated_caption.Text = AppStrings.dateJoined;
            border_badge.IsVisible = grd_joinedStudentsContent.IsVisible = false;
        }
    }

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        if (_sessionInfo.CreationState == SessionDto.SessionCreationState.Hosted) {
            var allJoinedStudents = await _dbService.GetAllJoinedStudentsAsync(_sessionInfo.SessionId);

            lst_joinedStudents.ItemsSource = allJoinedStudents;
            lbl_noStudentsAvailable.IsVisible = !allJoinedStudents.Any();
        }
    }

    private static string GetTotalJoinedStudentsString(ushort totalStudents) {
        if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar")) {
            if (totalStudents == 0)
                return "لا طلاب";

            return totalStudents switch {
                1 => "طالب واحد فقط",
                2 => "طالبان اثنان",
                >= 3 and <= 10 => $"{totalStudents} طلاب إجمالًا",
                _ => $"{totalStudents} طالب إجمالًا"
            };
        }

        if (totalStudents == 0)
            return "No students";

        return $"{totalStudents} student{(totalStudents > 1 ? "s in total" : "in total")}";
    }
}
