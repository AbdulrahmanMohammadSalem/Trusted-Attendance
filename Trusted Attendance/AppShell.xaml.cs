using Trusted_Attendance.User_Interface.Pages;

namespace Trusted_Attendance;

public partial class AppShell : Shell {
    public AppShell() {
        InitializeComponent();
        
        Routing.RegisterRoute(nameof(Page_About), typeof(Page_About));
        Routing.RegisterRoute(nameof(Page_CreateSession), typeof(Page_CreateSession));
        Routing.RegisterRoute(nameof(Page_ActiveSession), typeof(Page_ActiveSession));
        Routing.RegisterRoute(nameof(Page_JoinSession), typeof(Page_JoinSession));
        Routing.RegisterRoute(nameof(Page_ShowAllHistory), typeof(Page_ShowAllHistory));
    }
}
