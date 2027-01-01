using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace MerrillConverter.App.ViewModel;

/// <summary>
/// The files of the file list as the window shows them. Many files are
/// removed at once: with one notification for each, the list view would go
/// through its whole selection every time.
/// </summary>
internal sealed class FileCollection : ObservableCollection<FileItemViewModel>
{
    /// <summary>Removes files, with a single notification.</summary>
    public void RemoveAll(IReadOnlyCollection<FileItemViewModel> files)
    {
        CheckReentrancy();
        var removed = files.ToHashSet();
        if (((List<FileItemViewModel>)Items).RemoveAll(removed.Contains) == 0)
        {
            return;
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
