using System.ComponentModel;

namespace Trusted_Attendance.Models;

public class StudentViewModel(string studentName, DateTime joiningTime) : INotifyPropertyChanged {
    public ushort Order {
        get;
        set {
            if (value != field) {
                field = value;
                OnPropertyChanged(nameof(Order));
            }
        }
    }
    public string StudentName { get; } = studentName;
    public DateTime JoiningTime { get; } = joiningTime;

    public event PropertyChangedEventHandler PropertyChanged;

    protected void OnPropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
