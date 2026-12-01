namespace Trusted_Attendance.User_Interface.Other_Components;

public sealed partial class ValidatedEntry : Entry {
    public static readonly BindableProperty HasErrorProperty = BindableProperty.Create(nameof(HasError), typeof(bool), typeof(ValidatedEntry), defaultValue: false, BindingMode.TwoWay);

    public bool HasError {
        get => (bool) GetValue(HasErrorProperty);
        set => SetValue(HasErrorProperty, value);
    }

    public ValidatedEntry() => TextChanged += (_, _) => HasError = false;
}
