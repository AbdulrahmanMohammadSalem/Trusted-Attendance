using System.Globalization;
using System.Windows.Input;

namespace Trusted_Attendance.User_Interface.Pages;

public partial class Page_About : ContentPage {
	public Page_About() {
		InitializeComponent();
        
        lbl_mainContent.FormattedText = ConstructAboutContent();
        lbl_mainContent.LineHeight = 3;
	}

	private static FormattedString ConstructAboutContent() {
        var res = Application.Current.Resources;
        var highlighted = Application.Current.RequestedTheme == AppTheme.Dark ? (Color) res["Accent_Dark"] : (Color) res["Accent_Light"];
        
		if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ar"))
			return ConstructAboutContent_Arabic(highlighted);

		return ConstructAboutContent_Default(highlighted);
	}

    private static FormattedString ConstructAboutContent_Default(Color highlighted) => new() {
        Spans = {
            new Span { Text = "Student " },
            new Span { Text = "Abdulrahman Mohammad El-Sayed Ibrahim Salem", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = " designed and implemented this project at the request of Professor " },
            new Span { Text = "Abeer Tawakkol", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = ", Head of the " },
            new Span { Text = "Artificial Intelligence Engineering Program", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = " at the " },
            new Span { Text = "Faculty of Engineering", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = ", " },
            new Span { Text = "Mansoura University", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = ". The project aims to record student attendance without relying on pen and paper, enhance the reliability of the recorded names, and reduce the time required for the process." }
        }
    };

    private static FormattedString ConstructAboutContent_Arabic(Color highlighted) => new() { 
		Spans = {
            new Span { Text = "تولى الطالب " },
            new Span { Text = "عبد الرحمن محمد السيد إبراهيم سالم", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = " تصميم وتنفيذ هذا المشروع، وذلك بطلب من الأستاذة " },
            new Span { Text = "عبير توكل", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = "، رئيس برنامج " },
            new Span { Text = "هندسة الذكاء الاصطناعي", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = "، " },
            new Span { Text = "كلية الهندسة", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = "، " },
            new Span { Text = "جامعة المنصورة", FontAttributes = FontAttributes.Bold, TextColor = highlighted },
            new Span { Text = "، وذلك لتسجيل حضور الطلاب دون الاعتماد على الورقة والقلم، ولزيادة موثوقية الأسماء المسجلة، وتقليل مدة الإجراء." }
        }
	};

    private static async Task Run(string url) => await Launcher.Default.OpenAsync(url);

    private async void HandleMyNameClicked(object sender, TappedEventArgs e) => await Run("https://github.com/AbdulrahmanMohammadSalem");

    private async void HandleTheirNameClicked(object sender, TappedEventArgs e) => await Run("https://icons8.com/");
}
