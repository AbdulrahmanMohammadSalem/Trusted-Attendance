using System.ComponentModel;
using System.Globalization;
using Trusted_Attendance.Resources.Strings;

namespace Trusted_Attendance.Models.Bluetooth_Models;

public abstract class DiscoveredSessionBase(int sessionId, string sessionName, string deviceAddress, bool isConnectable) : INotifyPropertyChanged {
    public int SessionId { get; set; } = sessionId;

    public string SessionName { 
        get;
        set { 
            if (!value.Equals(field)) {
                field = value;
                OnPropertyChanged(nameof(SessionName));
            }
        } 
    } = sessionName;

    public string DeviceAddress { get; set; } = deviceAddress;

    public bool IsConnectable { 
        get;
        set { 
            if (value != field) {
                field = value;
                OnPropertyChanged(nameof(IsConnectable));
            }
        }
    } = isConnectable;

    public event PropertyChangedEventHandler PropertyChanged;

    public override int GetHashCode() => SessionId.GetHashCode();

    public override bool Equals(object obj) => obj is DiscoveredSessionBase other && SessionId == other.SessionId;

    protected void OnPropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed partial class DiscoveredSessionBackend(int sessionId, int hostId, string sessionName, string deviceAddress, bool isConnectable, int signalStrengthInDmb) : DiscoveredSessionBase(sessionId, sessionName, deviceAddress, isConnectable) {
    public int HostId { get; } = hostId;
    public int SignalStrengthInDmb { get; set; } = signalStrengthInDmb;

    public DiscoveredSessionBackend Clone() => new(SessionId, HostId, SessionName, DeviceAddress, IsConnectable, SignalStrengthInDmb);

    public DiscoveredSessionFrontend ToFrontend() => new(default, SessionId, SessionName, DeviceAddress, IsConnectable, SignalStrengthToString(SignalStrengthInDmb));

    public override string ToString() => $"SessionName: {SessionName}, Device Address: {DeviceAddress}, SignalStrengthInDmb: {SignalStrengthInDmb}";

    public static implicit operator DiscoveredSessionBackend(int sessionId) => new(sessionId, default, default, default, default, default);

    public static string SignalStrengthToString(int rssi) => rssi switch {
        >= -50 => AppStrings.excellent,
        >= -70 => AppStrings.good,
        >= -90 => AppStrings.weak,
        _ => AppStrings.veryWeak
    };
}

public sealed partial class DiscoveredSessionFrontend(byte order, int sessionId, string sessionName, string deviceAddress, bool isConnectable, string signalStrength) : DiscoveredSessionBase(sessionId, sessionName, deviceAddress, isConnectable) {
    public byte Order { 
        get;
        set { 
            if (value != field) {
                field = value;
                OnPropertyChanged(nameof(Order));
            }
        }
    } = order;

    public string SignalStrength {
        get;
        set {
            if (!value.Equals(field)) {
                field = value;
                OnPropertyChanged(nameof(SignalStrength));
            }
        }
    } = signalStrength;

    public static implicit operator DiscoveredSessionFrontend(int sessionId) => new(default, sessionId, default, default, default, default);
}

public sealed record DiscoveredSessionReplacedEventArgs(DiscoveredSessionFrontend OldValue, DiscoveredSessionFrontend NewValue);

public sealed record DiscoveredSessionSignalStrengthChangedEventArgs(int SessionId, int NewValue);

