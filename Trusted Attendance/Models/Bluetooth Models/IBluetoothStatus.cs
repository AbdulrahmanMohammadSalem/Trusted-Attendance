using System;
using System.Collections.Generic;
using System.Text;

namespace Trusted_Attendance.Models.Bluetooth_Models;

public interface IBluetoothStatus {
    /// True if the Bluetooth radio is powered on.
    Task<bool> IsEnabledAsync();

    /// Raised with true/false when the user toggles Bluetooth.
    event EventHandler<bool> StateChanged;
}
