using System.Diagnostics;
using Bluetooth.Abstractions.Exceptions;

namespace Trusted_Attendance.Models.Bluetooth_Models;

/// <summary>
/// Bluetooth.Maui reports failures that happen inside native callbacks (late "services discovered" results,
/// failures during disposal, ...) through BluetoothUnhandledExceptionListener. When NO listener is registered the
/// library re-throws them on the Android callback thread, which kills the process (JavaProxyThrowable) and cannot be
/// caught by any try/catch in app code. Registering one listener once at startup turns those crashes into log lines.
///
/// Call <see cref="Register"/> once from MauiProgram.CreateMauiApp() (before builder.Build()).
/// </summary>
internal static class BluetoothGlobalExceptionHandler {
    private static BluetoothUnhandledExceptionListener _listener;

    public static void Register() {
        // The library also keeps a static reference to the listener; the field just makes the intent explicit.
        _listener ??= new BluetoothUnhandledExceptionListener((sender, args) =>
            Debug.WriteLine($"[Bluetooth] Unhandled library exception from {sender?.GetType().Name ?? "unknown"}: {args.Exception}"));
    }
}
