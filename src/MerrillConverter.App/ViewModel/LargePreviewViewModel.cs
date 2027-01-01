using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;

namespace MerrillConverter.App.ViewModel;

/// <summary>
/// The state of the window with the large preview (SRS-UI-037, SRS-UI-038):
/// the camera image of the file that is selected in the main window, and the
/// way to the previous and the next file (SRS-UI-056).
/// </summary>
/// <remarks>
/// Until the large image has been read, the small preview of the main window
/// stands in its place, so that going through the list feels immediate. The
/// object follows the main window until it is disposed.
/// </remarks>
public sealed class LargePreviewViewModel : ObservableObject, IDisposable
{
    private readonly MainViewModel _main;
    private readonly IPictureReader _pictureReader;
    private readonly Action<Action> _dispatch;
    private readonly TimeSpan _delay;
    private CancellationTokenSource? _cancellation;
    private FileItemViewModel? _file;
    private BitmapSource? _largeImage;
    private bool _isUnavailable;

    internal LargePreviewViewModel(MainViewModel main, IPictureReader pictureReader, Action<Action> dispatch, TimeSpan delay)
    {
        _main = main;
        _pictureReader = pictureReader;
        _dispatch = dispatch;
        _delay = delay;
        PreviousCommand = new RelayCommand(() => Go(-1), () => Neighbour(-1) is not null);
        NextCommand = new RelayCommand(() => Go(1), () => Neighbour(1) is not null);
        _main.PropertyChanged += OnMainPropertyChanged;
        _main.Files.CollectionChanged += OnFilesChanged;
        Read(_main.ShownFile);
    }

    /// <summary>The title of the window: the name of the file, followed by what the window shows.</summary>
    public string Title => _file is null ? Texts.Get("Preview_WindowTitle") : $"{_file.Name} \u2013 {Texts.Get("Preview_WindowTitle")}";

    /// <summary>The place of the file in the file list, for example "3 of 14"; empty without a file.</summary>
    public string PositionText => Index is >= 0 and var index
        ? string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_Position"), index + 1, _main.Files.Count)
        : string.Empty;

    /// <summary>The image to show: the large one or, until it has been read, the small one of the main window.</summary>
    public BitmapSource? Image => _largeImage ?? (_isUnavailable ? null : _main.Preview);

    /// <summary>The camera image with all its pixels; <see langword="null"/> until it has been read.</summary>
    public BitmapSource? LargeImage
    {
        get => _largeImage;
        private set
        {
            if (SetProperty(ref _largeImage, value))
            {
                OnPropertyChanged(nameof(Image));
            }
        }
    }

    /// <summary>Whether the camera image cannot be read; the window then says so.</summary>
    public bool IsUnavailable
    {
        get => _isUnavailable;
        private set
        {
            if (SetProperty(ref _isUnavailable, value))
            {
                OnPropertyChanged(nameof(Image));
            }
        }
    }

    /// <summary>The message in place of an image that cannot be read.</summary>
    public string UnavailableText => Texts.Get("Preview_Unavailable");

    /// <summary>Selects the previous file of the file list; at its beginning nothing happens.</summary>
    public RelayCommand PreviousCommand { get; }

    /// <summary>Selects the next file of the file list; at its end nothing happens.</summary>
    public RelayCommand NextCommand { get; }

    /// <summary>Ends the reading and no longer follows the main window.</summary>
    public void Dispose()
    {
        _main.PropertyChanged -= OnMainPropertyChanged;
        _main.Files.CollectionChanged -= OnFilesChanged;
        _cancellation?.Cancel();
        _cancellation = null;
    }

    private void OnMainPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.ShownFile):
                Read(_main.ShownFile);
                break;

            case nameof(MainViewModel.Preview):
                OnPropertyChanged(nameof(Image));
                break;
        }
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs e) => OnPlaceChanged();

    private void OnPlaceChanged()
    {
        OnPropertyChanged(nameof(PositionText));
        PreviousCommand.RaiseCanExecuteChanged();
        NextCommand.RaiseCanExecuteChanged();
    }

    private int Index => _file is null ? -1 : _main.Files.IndexOf(_file);

    private void Read(FileItemViewModel? file)
    {
        // Not disposed: the work that it ends may still use the token.
        _cancellation?.Cancel();
        _cancellation = null;
        _file = file;
        OnPropertyChanged(nameof(Title));
        OnPlaceChanged();
        LargeImage = null;
        IsUnavailable = false;
        if (file is null)
        {
            return;
        }

        _cancellation = new CancellationTokenSource();
        CancellationToken cancellationToken = _cancellation.Token;
        string path = file.Entry.SourcePath;
        BackgroundReading.Start(() => _pictureReader.ReadLargePreview(path, cancellationToken), _delay, _dispatch, image =>
        {
            LargeImage = image;
            IsUnavailable = image is null;
        }, cancellationToken);
    }

    private FileItemViewModel? Neighbour(int distance)
    {
        int index = Index;
        return index >= 0 && index + distance >= 0 && index + distance < _main.Files.Count ? _main.Files[index + distance] : null;
    }

    private void Go(int distance)
    {
        if (Neighbour(distance) is { } file)
        {
            _main.SelectFile(file);
        }
    }
}
