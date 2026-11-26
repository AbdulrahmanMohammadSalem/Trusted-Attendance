using Android.Bluetooth;
using Android.Content;
using Trusted_Attendance.Models.Bluetooth_Models;

namespace Trusted_Attendance;

public class BluetoothStatus : IBluetoothStatus {
    private readonly BluetoothAdapter adapter;
    private StateReceiver receiver;
    private EventHandler<bool> changed;

    public BluetoothStatus() {
        var manager = Android.App.Application.Context.GetSystemService(Context.BluetoothService) as BluetoothManager;
        adapter = manager?.Adapter;
    }

    public Task<bool> IsEnabledAsync() => Task.FromResult(adapter?.IsEnabled == true);

    public event EventHandler<bool> StateChanged {
        add {
            if (changed is null) {
                receiver = new StateReceiver(on => changed?.Invoke(this, on));
                Android.App.Application.Context.RegisterReceiver(
                    receiver, new IntentFilter(BluetoothAdapter.ActionStateChanged));
            }
            changed += value;
        }
        remove {
            changed -= value;
            if (changed is null && receiver is not null) {
                Android.App.Application.Context.UnregisterReceiver(receiver);
                receiver = null;
            }
        }
    }

    sealed class StateReceiver(Action<bool> callback) : BroadcastReceiver {
        public override void OnReceive(Context context, Intent intent) {
            if (intent?.Action != BluetoothAdapter.ActionStateChanged) return;

            var state = (State) intent.GetIntExtra(BluetoothAdapter.ExtraState, -1);
            if (state == State.On) callback(true);
            else if (state == State.Off) callback(false);   // ignore TurningOn/TurningOff
        }
    }
}
