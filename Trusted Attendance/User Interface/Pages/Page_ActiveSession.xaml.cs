using CommunityToolkit.Maui.Extensions;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Windows.Input;
using Trusted_Attendance.Models;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Resources.Strings;
using Trusted_Attendance.User_Interface.Other_Components;
using Trusted_Attendance.User_Interface.Popups;

namespace Trusted_Attendance.User_Interface.Pages;

[QueryProperty(nameof(SessionName), "SessionName")]
public partial class Page_ActiveSession : ContentPage {
    private readonly LocalDbService _dbService;
    private readonly BluetoothBroadcasterService _broadcasterService;
    public readonly ObservableCollection<StudentViewModel> _joinedStudents = [];
    private readonly DateTime _sessionCreationDate = DateTime.Now;
    private bool _popupShown = false;

	public string SessionName { get; set; }
    public ICommand CollectionItemLongPressCommand { get; }

	public Page_ActiveSession(BluetoothBroadcasterService bluetoothScannerService, LocalDbService dbService) {
        _broadcasterService = bluetoothScannerService;
        _dbService = dbService;

        CollectionItemLongPressCommand = new Command<StudentViewModel>(async item => await HandleCollectionItemLongPressAsync(item));

        AttachServiceEvents();

        InitializeComponent();

        _joinedStudents.CollectionChanged += OnItemsChanged;
        lst_studentNames.ItemsSource = _joinedStudents;

		Shell.SetBackButtonBehavior(this, new BackButtonBehavior {
			Command = new Command(HandleBackArrowClick)
		});
	}

    // The broadcaster is a singleton that outlives this page, so the page must unsubscribe when it is really left,
    // otherwise every finished session leaves a dead page handling events.
    private void AttachServiceEvents() {
        DetachServiceEvents();
        _broadcasterService.StudentIdentified += HandleStudentIdentified;
        _broadcasterService.BluetoothStateChanged += HandleBluetoothStateChanged;
    }

    private void DetachServiceEvents() {
        _broadcasterService.StudentIdentified -= HandleStudentIdentified;
        _broadcasterService.BluetoothStateChanged -= HandleBluetoothStateChanged;
    }

    private async void HandleBluetoothStateChanged(object sender, bool active) {
        try {
            if (active) {
                border_identityMark.BackgroundColor = AppHelpers.PageIdentityMarkBackgroundColor;
                imgIdentityTint.TintColor = lbl_pageTitle.TextColor = AppHelpers.AccentColor;
                lbl_sessionTitle.TextColor = AppHelpers.MainTextColor;
                border_onlineStudents.BackgroundColor = AppHelpers.BadgeColor;
                lbl_joinedStudentsCount.TextColor = AppHelpers.BadgeTextColor;
                boxView_onlineStudentsDot.Color = AppHelpers.BadgeDotColor;

                await AppHelpers.MakeSnackbarAsync(AppStrings.msg_sessionHasBeenResumed);
            }
            else {
                border_identityMark.BackgroundColor = border_onlineStudents.BackgroundColor = AppHelpers.DangerBackgroundColor;
                imgIdentityTint.TintColor = lbl_pageTitle.TextColor = lbl_joinedStudentsCount.TextColor = boxView_onlineStudentsDot.Color = lbl_sessionTitle.TextColor = AppHelpers.DangerTextColor;

                await AppHelpers.MakeSnackbarAsync(AppStrings.msg_sessionHasBeenStopped);
            }
        }
        catch (Exception ex) {
            Debug.WriteLine($"[ActiveSession] Updating the Bluetooth state UI failed: {ex}");
        }
    }

    private void OnItemsChanged(object sender, NotifyCollectionChangedEventArgs e) {
        if (e.Action == NotifyCollectionChangedAction.Add)
            _joinedStudents.Last().Order = (ushort) _joinedStudents.Count;

        if (e.Action == NotifyCollectionChangedAction.Remove) {
            for (var i = (ushort) e.OldStartingIndex; i < _joinedStudents.Count; i++)
                _joinedStudents[i].Order--;
        }
    }

    // Raised on the main thread by the broadcaster (it also contains exceptions thrown here).
    private void HandleStudentIdentified(object sender, string studentName) {
        _joinedStudents.Add(new StudentViewModel(studentName, DateTime.Now));
        lbl_joinedStudentsCount.Text = _joinedStudents.Count.ToString();
        lbl_noStudentsOnline.IsVisible = false;
    }
    
    protected override bool OnBackButtonPressed() {
        HandleBackArrowClick();
        return true;
    }

    protected override async void OnNavigatedTo(NavigatedToEventArgs args) {
        base.OnNavigatedTo(args);

        try {
            if (_popupShown) {
                _popupShown = false;
                return;
            }

            AttachServiceEvents();

            if (await _broadcasterService.EnsurePermissionsAsync()) {
                try {
                    await Task.Run(async () => await _broadcasterService.InitiateAfterPermissionsAsync(SessionName));
                    return;
                }
                catch (Exception ex) {
                    Debug.WriteLine($"[ActiveSession] Starting the session failed: {ex}");
                }
            }

            _popupShown = true;
            DetachServiceEvents();
            await Shell.Current.ShowPopupAsync(new Popup_Alert(AppStrings.alert, AppStrings.msg_bluetoothAccessIsRequired, AppStrings.ok), AppHelpers.PopupOptions);
            await Shell.Current.GoToAsync("../..");
        }
        catch (Exception ex) {
            Debug.WriteLine($"[ActiveSession] OnNavigatedTo failed: {ex}");
        }
    }

    protected override void OnAppearing() {
        base.OnAppearing();

        if (!_popupShown)
            lbl_sessionTitle.Text = SessionName;
    }

    private async void HandleBackArrowClick() {
        try {
            _popupShown = true;

            if (!(await Shell.Current.ShowPopupAsync<bool>(new Popup_Alert(AppStrings.cancelSession, AppStrings.msg_cancelSessionConfirm, AppStrings.cancelSession, AppStrings.returnToSession), AppHelpers.PopupOptions)).Result)
                return;

            // Session cancellation logic:
            await _broadcasterService.TerminateAsync();
            DetachServiceEvents();
            await Shell.Current.GoToAsync("../..");
        }
        catch (Exception ex) {
            Debug.WriteLine($"[ActiveSession] Cancelling the session failed: {ex}");
        }
	}

    private async void HandleBtnCloseClicked(object sender, EventArgs e) {
        try {
            _popupShown = true;

            if (!(await Shell.Current.ShowPopupAsync<bool>(new Popup_Alert(AppStrings.confirm, AppStrings.msg_completeSessionConfirm, AppStrings.complete, AppStrings.cancel), AppHelpers.PopupOptions)).Result)
                return;

            // Session completion logic:
            await _broadcasterService.TerminateAsync();
            DetachServiceEvents();
            await _dbService.SaveCreatedSessionAsync(GetCreatedSessionDto(), GetJoinedStudentsDtos());
            await Shell.Current.GoToAsync("../..");
            await AppHelpers.MakeSnackbarAsync(AppStrings.msg_sessionHasBeenSavedToHistory);
        }
        catch (Exception ex) {
            Debug.WriteLine($"[ActiveSession] Completing the session failed: {ex}");
        }
    }

    private Dictionary<StudentDto, DateTime> GetJoinedStudentsDtos() => _joinedStudents.ToDictionary(
        student => new StudentDto { StudentName = student.StudentName },
        student => student.JoiningTime
    );

    private SessionDto GetCreatedSessionDto() => new() {
        SessionName = SessionName,
        CreationDate = _sessionCreationDate,
        TerminationDate = DateTime.Now,
        CreationState = SessionDto.SessionCreationState.Hosted
    };

    private async void HandleBtnAddStudentClicked(object sender, TappedEventArgs e) {
        try {
            _popupShown = true;

            var popupResult = await Shell.Current.ShowPopupAsync<string>(new Popup_AddStudent(), AppHelpers.PopupOptions);

            if (popupResult.Result is not null) {
                _joinedStudents.Add(new StudentViewModel(popupResult.Result, DateTime.Now));
                lbl_joinedStudentsCount.Text = _joinedStudents.Count.ToString();
                lbl_noStudentsOnline.IsVisible = false;
            }
        }
        catch (Exception ex) {
            Debug.WriteLine($"[ActiveSession] Adding a student failed: {ex}");
        }
    }

    private async Task HandleCollectionItemLongPressAsync(StudentViewModel item) {
        if (HapticFeedback.IsSupported)
            HapticFeedback.Default.Perform(HapticFeedbackType.Click);

        _popupShown = true;
        if ((await Shell.Current.ShowPopupAsync<bool>(new Popup_Alert(AppStrings.confirm, AppStrings.msg_confirmRemoveStudentFromSession, AppStrings.remove, AppStrings.cancel), AppHelpers.PopupOptions)).Result) {
            _joinedStudents.Remove(item);
            lbl_joinedStudentsCount.Text = _joinedStudents.Count.ToString();
            lbl_noStudentsOnline.IsVisible = _joinedStudents.Count == 0;
        }
    }
}
