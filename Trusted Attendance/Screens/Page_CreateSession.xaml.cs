using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Trusted_Attendance.Models;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.Screens;

[QueryProperty(nameof(SessionName), "SessionName")]
public partial class Page_NewSession : ContentPage {
    private readonly LocalDbService _dbService;
    private readonly BluetoothBroadcasterService _broadcasterService;
    public readonly ObservableCollection<StudentViewModel> _enrolledStudents = [];
    private readonly DateTime _sessionCreationDate = DateTime.Now;

	public string SessionName { get; set; }

	public Page_NewSession(BluetoothBroadcasterService bluetoothScannerService, LocalDbService dbService) {
        _broadcasterService = bluetoothScannerService;
        _dbService = dbService;

        _broadcasterService.BluetoothPermissionDenied += HandleBluetoothPermissionDenied;
        _broadcasterService.StudentIdentified += HandleStudentIdentified;

        InitializeComponent();

        _enrolledStudents.CollectionChanged += OnItemsChanged;
        lst_studentNames.ItemsSource = _enrolledStudents;

		Shell.SetBackButtonBehavior(this, new BackButtonBehavior {
			Command = new Command(HandleBackArrowClick)
		});
	}

    private void OnItemsChanged(object sender, NotifyCollectionChangedEventArgs e) {
        if (e.Action == NotifyCollectionChangedAction.Add)
            _enrolledStudents.Last().Order = (short) _enrolledStudents.Count;
    }

    private async void HandleStudentIdentified(object sender, string studentName) {
        _enrolledStudents.Add(new StudentViewModel(studentName, DateTime.Now));
        lbl_activeConnectionsCount.Text = _enrolledStudents.Count.ToString();
        lbl_noStudentsOnline.IsVisible = false;
    }
    
    protected override bool OnBackButtonPressed() {
        HandleBackArrowClick();
        return true;
    }

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        lbl_sessionTitle.Text = SessionName;

        await _broadcasterService.InitiateAsync(SessionName);
    }

    private async void HandleBluetoothPermissionDenied(object sender, EventArgs e) =>
        await DisplayAlertAsync(AppStrings.error, AppStrings.msg_bluetoothAccessIsRequired, AppStrings.ok);

    private async void HandleBackArrowClick() {
		if (!await DisplayAlertAsync(AppStrings.cancelSession, AppStrings.msg_cancelSessionConfirm, AppStrings.cancelSession, AppStrings.returnToSession))
			return;

        // Session cancellation logic:
        await _broadcasterService.TerminateAsync();
		await Shell.Current.GoToAsync("..");
	}

    private async void HandleBtnCloseClicked(object sender, EventArgs e) {
        if (!await DisplayAlertAsync(AppStrings.confirm, AppStrings.msg_completeSessionConfirm, AppStrings.complete, AppStrings.cancel))
            return;

        // Session completion logic:
        await _broadcasterService.TerminateAsync();
        await _dbService.SaveSessionAsync(GetActiveSession(), GetActiveStudents());
        await Shell.Current.GoToAsync("..");
    }

    private StudentDto[] GetActiveStudents() => [.. _enrolledStudents.Select(es => new StudentDto { StudentName = es.StudentName })];

    private SessionDto GetActiveSession() => new() {
        SessionName = SessionName,
        CreationDate = _sessionCreationDate,
        TerminationDate = DateTime.Now,
        CreationState = SessionDto.SessionCreationState.Hosted
    };
}
