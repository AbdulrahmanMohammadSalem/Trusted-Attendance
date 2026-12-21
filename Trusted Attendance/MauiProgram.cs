using Bluetooth.Maui;
using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using Trusted_Attendance.Models.Bluetooth_Models;
using Trusted_Attendance.Models.Database;
using Trusted_Attendance.User_Interface.Other_Components;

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

            builder.Services
                .AddSingleton<BluetoothScannerService>()
                .AddSingleton<BluetoothBroadcasterService>()
                .AddSingleton<IBluetoothStatus, BluetoothStatus>()
                .AddSingleton<LocalDbService>()
                .AddBluetoothServices();

            BluetoothGlobalExceptionHandler.Register();
#if DEBUG
            builder.Logging.AddDebug();
#endif

#if ANDROID
            EntryHandler.Mapper.AppendToMapping(nameof(ValidatedEntry.HasError), (handler, view) => {
                if (view is not ValidatedEntry entry)
                    return;

                Color commonColor;

                if (entry.HasError) {
                    commonColor = AppHelpers.DangerTextColor;
                    entry.TextColor = commonColor;
                    handler.PlatformView.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(commonColor.ToPlatform());
                }
                else {
                    commonColor = AppHelpers.MainTextColor;
                    entry.TextColor = commonColor;
                    handler.PlatformView.BackgroundTintList = entry.IsFocused ? Android.Content.Res.ColorStateList.ValueOf(AppHelpers.AccentColor.ToPlatform()) : Android.Content.Res.ColorStateList.ValueOf(commonColor.ToPlatform());
                }
            });

            EntryHandler.Mapper.AppendToMapping(nameof(ValidatedEntry.IsFocused), (handler, view) => {
                if (view is not ValidatedEntry entry || entry.HasError)
                    return;

                var commonColor = AppHelpers.MainTextColor;
                entry.TextColor = commonColor;
                handler.PlatformView.BackgroundTintList = entry.IsFocused ? Android.Content.Res.ColorStateList.ValueOf(AppHelpers.AccentColor.ToPlatform()) : Android.Content.Res.ColorStateList.ValueOf(commonColor.ToPlatform());
            });
#endif

            return builder.Build();
        }
    }
}
