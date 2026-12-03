using System.Collections.ObjectModel;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_StudentsHistory : ContentPage {
    private LocalDbService _dbService;
    private ObservableCollection<OrderedDto<StudentDto>> _allStudents;

    public Page_StudentsHistory() => InitializeComponent();

    public async Task InjectDbServiceAsync(LocalDbService service) {
        _dbService = service;

        _allStudents = new ObservableCollection<OrderedDto<StudentDto>>(await _dbService.GetAllStudentsAsync());

        lst_students.ItemsSource = _allStudents;
        lbl_noStudentsAvailable.IsVisible = _allStudents.Count == 0;
        lbl_totalStudents.Text = $"{_allStudents.Count} {AppStrings.total}";
    }

    private async void HandleStudentsCollectionSelectionChanged(object sender, SelectionChangedEventArgs e) {
        var selectedStudent = (OrderedDto<StudentDto>) lst_students.SelectedItem;

        if (selectedStudent is null)
            return;

        lst_students.SelectedItem = null;

        if (Parent is Page_ShowAllHistory parent)
            await parent.NavigateTo(new Page_StudentDetails(selectedStudent.Dto, _dbService));
    }
}
