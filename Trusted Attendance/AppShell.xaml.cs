using Trusted_Attendance.Screens;

namespace Trusted_Attendance;

public partial class AppShell : Shell {
    public AppShell() {
        InitializeComponent();

        Routing.RegisterRoute(nameof(Page_HomeScreen), typeof(Page_HomeScreen));
        Routing.RegisterRoute(nameof(Page_NewSession), typeof(Page_NewSession));
        Routing.RegisterRoute(nameof(Page_JoinSession), typeof(Page_JoinSession));
        Routing.RegisterRoute(nameof(Page_ShowAllHistory), typeof(Page_ShowAllHistory));
    }
}
