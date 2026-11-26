using System;
using System.Collections.Generic;
using System.Text;
using Trusted_Attendance.Models.Bluetooth_Models;
using Windows.Devices.Radios;

namespace Trusted_Attendance; 

public class BluetoothStatus : IBluetoothStatus {
    Radio radio;

    public event EventHandler<bool> StateChanged;

    async Task<Radio> GetRadioAsync() {
        if (radio is not null) return radio;

        if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
            return null;

        var radios = await Radio.GetRadiosAsync();
        radio = radios.FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
        radio?.StateChanged += (s, _) => StateChanged?.Invoke(this, s.State == RadioState.On);

        return radio;
    }

    public async Task<bool> IsEnabledAsync() => (await GetRadioAsync())?.State == RadioState.On;
}
