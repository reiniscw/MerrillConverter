using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MerrillConverter.App.ViewModel;

/// <summary>
/// Base class of a view model: change notification for data binding (one of
/// the two helper classes of section 8.5 of the architecture documentation).
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Sets the field and reports the change, when the value differs from the
    /// one in the field.
    /// </summary>
    /// <returns>Whether the value has changed.</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>Reports that the value of a property has changed.</summary>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
