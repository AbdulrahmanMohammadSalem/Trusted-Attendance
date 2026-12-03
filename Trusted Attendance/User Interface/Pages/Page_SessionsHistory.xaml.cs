using System.Collections.ObjectModel;
using Trusted_Attendance.Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.Models.Database.Domain_Models;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_SessionsHistory : ContentPage {
    public enum SessionHistoryView : byte {
        CreatedSessions,
        HostedSessions
    }

    private LocalDbService _dbService;

    private ObservableCollection<OrderedDto<SessionDto>> _createdSessions;
    private ObservableCollection<OrderedDto<SessionDto>> _joinedSessions;
    private SessionHistoryView _activeSessionsView;

    public Page_SessionsHistory() => InitializeComponent();

    public async Task InjectDbServiceAsync(LocalDbService service) {
        _dbService = service;

        _createdSessions = new ObservableCollection<OrderedDto<SessionDto>>(await _dbService.GetAllCreatedSessionsAsync());
        _joinedSessions = new ObservableCollection<OrderedDto<SessionDto>>(await _dbService.GetAllJoinedSessionsAsync());

        _activeSessionsView = SessionHistoryView.CreatedSessions;

        if (!Preferences.ContainsKey(Globals.LastOpenedSessionHistoryViewPreferenceKey))
            Preferences.Set(Globals.LastOpenedSessionHistoryViewPreferenceKey, (byte) _activeSessionsView);
        else
            _activeSessionsView = (SessionHistoryView) Preferences.Get(Globals.LastOpenedSessionHistoryViewPreferenceKey, (byte) SessionHistoryView.CreatedSessions);

        RefreshSessionsView();
    }

    private void RefreshSessionsView() {
        ObservableCollection<OrderedDto<SessionDto>> targetView; // Just a reference, nothing huge. I love reference types.

        if (_activeSessionsView == SessionHistoryView.CreatedSessions) {
            targetView = _createdSessions;
            lbl_upperCaption.Text = AppStrings.sessionsHistory_allCap_created;
            lbl_title.Text = AppStrings.sessionsHistory_createdCaption;
        }
        else {
            targetView = _joinedSessions;
            lbl_upperCaption.Text = AppStrings.sessionsHistory_allCap_joined;
            lbl_title.Text = AppStrings.sessionsHistory_joinedCaption;
        }

        lst_sessions.ItemsSource = targetView;
        lbl_noSessionsAvailable.IsVisible = targetView.Count == 0;
        lbl_totalSessions.Text = $"{targetView.Count} {AppStrings.total}";
    }

    private async void HandleBtnToggleHistoryClicked(object sender, TappedEventArgs e) {
        Preferences.Set(Globals.LastOpenedSessionHistoryViewPreferenceKey, (byte) (_activeSessionsView = 1 - _activeSessionsView));

        RefreshSessionsView();
    }

    private async void HandleSessionsCollectionSelectionChanged(object sender, SelectionChangedEventArgs e) {
        var selectedSession = (OrderedDto<SessionDto>) lst_sessions.SelectedItem;

        if (selectedSession is null)
            return;

        lst_sessions.SelectedItem = null;

        if (Parent is Page_ShowAllHistory parent)
            await parent.NavigateTo(new Page_SessionDetails(selectedSession.Dto, _dbService));
    }
}
