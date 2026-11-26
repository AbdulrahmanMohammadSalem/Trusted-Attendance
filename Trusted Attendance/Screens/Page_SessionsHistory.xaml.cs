using Trusted_Attendance.Models.Database;

namespace Trusted_Attendance.Screens;

public partial class Page_SessionsHistory : ContentPage {
    private LocalDbService _dbService;

    public Page_SessionsHistory() => InitializeComponent();

    public void InjectDbService(LocalDbService service) => _dbService = service;

    protected override async void OnAppearing() {
        base.OnAppearing();

        var allSessions = await _dbService.GetAllSessionsAsync();
        lst_sessions.ItemsSource = allSessions;
        lbl_noSessionsAvailable.IsVisible = allSessions.Length == 0;
    }
}
