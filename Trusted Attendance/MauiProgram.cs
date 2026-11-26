using Bluetooth.Maui;
using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;

namespace Trusted_Attendance {
    public static class MauiProgram {
        public static MauiApp CreateMauiApp() {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit()
                .ConfigureFonts(fonts => {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // Register Bluetooth services
            builder.Services.AddBluetoothServices();

            // Register your app services
            builder.Services.AddSingleton<BluetoothScannerService>();
            builder.Services.AddSingleton<BluetoothBroadcasterService>();
            builder.Services.AddSingleton<IBluetoothStatus, BluetoothStatus>();
            builder.Services.AddSingleton<LocalDbService>();
#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
