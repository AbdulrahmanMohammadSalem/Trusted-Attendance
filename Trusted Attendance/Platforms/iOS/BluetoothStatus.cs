using CoreBluetooth;
using CoreFoundation;
using Trusted_Attendance.Models.Bluetooth_Models;

namespace Trusted_Attendance;

public class BluetoothStatus : IBluetoothStatus{
    readonly CentralDelegate centralDelegate;
    readonly CBCentralManager manager;
    readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public event EventHandler<bool> StateChanged;

    public BluetoothStatus() {
        centralDelegate = new CentralDelegate(OnStateUpdated);   // keep a reference
        manager = new CBCentralManager(centralDelegate, DispatchQueue.MainQueue);
    }

    void OnStateUpdated(CBManagerState state) {
        if (state is not (CBManagerState.Unknown or CBManagerState.Resetting))
            ready.TrySetResult();

        StateChanged?.Invoke(this, state == CBManagerState.PoweredOn);
    }

    public async Task<bool> IsEnabledAsync() {
        await ready.Task;   // state is "Unknown" until the first delegate callback
        return manager.State == CBManagerState.PoweredOn;
    }

    sealed class CentralDelegate(Action<CBManagerState> callback) : CBCentralManagerDelegate {
        public override void UpdatedState(CBCentralManager central) => callback(central.State);
    }

}
