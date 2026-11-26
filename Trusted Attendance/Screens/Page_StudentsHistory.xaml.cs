using Trusted_Attendance.Models.Database;

namespace Trusted_Attendance.Screens;

public partial class Page_StudentsHistory : ContentPage {
    private LocalDbService _dbService;

    public Page_StudentsHistory() => InitializeComponent();

    public void InjectDbService(LocalDbService service) => _dbService = service;

    protected override async void OnAppearing() {
        base.OnAppearing();

        var students = await _dbService.GetAllStudentsAsync();
        lst_students.ItemsSource = students;
        lbl_noStudentsAvailable.IsVisible = students.Length == 0;
    }
}
