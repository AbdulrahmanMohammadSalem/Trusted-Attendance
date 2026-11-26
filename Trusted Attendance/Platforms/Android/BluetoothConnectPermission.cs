using Android;

namespace Trusted_Attendance.Platforms.Android;

public class BluetoothConnectPermission : Permissions.BasePlatformPermission {
    public override (string androidPermission, bool isRuntime)[] RequiredPermissions => [(Manifest.Permission.BluetoothConnect, true)];

    public static async Task<bool> EnsureBluetoothPermissionAsync() {
        if (DeviceInfo.Platform != DevicePlatform.Android)
            return true;

        var status = await Permissions.CheckStatusAsync<BluetoothConnectPermission>();

        if (status != PermissionStatus.Granted)
            status = await Permissions.RequestAsync<BluetoothConnectPermission>();

        return status == PermissionStatus.Granted;
    }
}
