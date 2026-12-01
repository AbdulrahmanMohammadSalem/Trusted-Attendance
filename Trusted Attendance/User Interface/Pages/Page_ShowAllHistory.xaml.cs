using Trusted_Attendance.Models.Database;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_ShowAllHistory : TabbedPage {
    private readonly LocalDbService _dbService;

    public Page_ShowAllHistory(LocalDbService dbService) {
		InitializeComponent();
        _dbService = dbService;
    }

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        await page_studentsHistory.InjectDbServiceAsync(_dbService);
        await page_sessionsHistory.InjectDbServiceAsync(_dbService);
    }

    public async Task NavigateTo(Page page) => await Navigation.PushAsync(page);
}
