using Trusted_Attendance.Models.Database;

namespace Trusted_Attendance.Screens;

public partial class Page_ShowAllHistory : TabbedPage
{
	public Page_ShowAllHistory(LocalDbService dbService)
	{
		InitializeComponent();

		page_studentsHistory.InjectDbService(dbService);
		page_sessionsHistory.InjectDbService(dbService);
    }
}
