using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using MerrillConverter.App.ViewModel;

namespace MerrillConverter.App;

/// <summary>
/// The main window. Its logic lies in <see cref="MainViewModel"/>; the code
/// here passes on only what cannot be bound: dragged files, the selection of
/// the file list, the choice of the language and the closing of the window,
/// shares the width of the file list among its columns and arranges the
/// window for its width. <see cref="WindowFitter"/> keeps the window inside
/// the screen, <see cref="WindowPlacer"/> reads and restores its place.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>The width of the file list with its controls from which on all of them have their full text.</summary>
    private const double FullTextWidth = 650;

    /// <summary>The smallest width of the column for the result.</summary>
    private const double MinResultWidth = 130;

    /// <summary>Whether the window is too narrow for the full texts of its controls.</summary>
    public static readonly DependencyProperty IsNarrowProperty = DependencyProperty.Register(
        nameof(IsNarrow), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    /// <summary>Whether the counts after a run are shown without their words, for want of room.</summary>
    public static readonly DependencyProperty HasShortCountsProperty = DependencyProperty.Register(
        nameof(HasShortCounts), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

    /// <summary>The colour of the primary text, which the theme changes with the app mode of Windows.</summary>
    private static readonly DependencyProperty PrimaryTextProperty = DependencyProperty.Register(
        "PrimaryText", typeof(Brush), typeof(MainWindow), new PropertyMetadata(null, OnPrimaryTextChanged));

    private static readonly Brush SecondaryTextOnLight = CreateBrush(0x5C);
    private static readonly Brush SecondaryTextOnDark = CreateBrush(0xC8);

    public MainWindow()
    {
        InitializeComponent();
        SetResourceReference(PrimaryTextProperty, "TextFillColorPrimaryBrush");
        WindowFitter.Attach(this);
        DataContextChanged += OnDataContextChanged;
        ((INotifyPropertyChanged)NameColumn).PropertyChanged += OnColumnChanged;
        ((INotifyPropertyChanged)DirectoryColumn).PropertyChanged += OnColumnChanged;
    }

    /// <summary>The window with the large preview, while it is open.</summary>
    private PreviewWindow? _previewWindow;

    /// <summary>Whether the large preview has changed the selection of the file list.</summary>
    private bool _selectedByPreview;

    /// <summary>The widths that the window has given the first two columns; others are the choice of the user and stay.</summary>
    private (double Name, double Directory) _sharedWidths;

    /// <summary>Whether files are being dragged over the window.</summary>
    private bool _isDraggedOver;

    public bool IsNarrow
    {
        get => (bool)GetValue(IsNarrowProperty);
        private set => SetValue(IsNarrowProperty, value);
    }

    public bool HasShortCounts
    {
        get => (bool)GetValue(HasShortCountsProperty);
        private set => SetValue(HasShortCountsProperty, value);
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    // The place of the last time (SRS-SET-008), before the window is fitted
    // into the screen, which the event of the base class does.
    protected override void OnSourceInitialized(EventArgs e)
    {
        if (ViewModel?.WindowPlacement is { } placement)
        {
            WindowPlacer.Restore(this, placement);
        }

        base.OnSourceInitialized(e);
    }

    // Esc closes the large preview and answers questions when it is pressed
    // down. When it is still held then, this window gets its repetitions; they
    // must not cancel the run (SRS-UI-049).
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape && e.IsRepeat)
        {
            e.Handled = true;
        }
    }

    // WPF takes a letter that no control has handled for an access key, also
    // without Alt; a mere "l" would clear the list (SRS-UI-049). With Alt the
    // text is empty and the letter is the system text. Open menus and lists of
    // choices have a source of their own and keep their letters.
    protected override void OnTextInput(TextCompositionEventArgs e)
    {
        base.OnTextInput(e);
        if (!string.IsNullOrEmpty(e.Text) && e.OriginalSource is DependencyObject source
            && PresentationSource.FromDependencyObject(source) == PresentationSource.FromVisual(this))
        {
            e.Handled = true;
        }
    }

    private static SolidColorBrush CreateBrush(byte grey)
    {
        var brush = new SolidColorBrush(Color.FromRgb(grey, grey, grey));
        brush.Freeze();
        return brush;
    }

    // Light primary text means the dark mode. In the high contrast mode the
    // colours of Windows are used as they are.
    private static void OnPrimaryTextChanged(DependencyObject window, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is SolidColorBrush brush)
        {
            ((MainWindow)window).Resources["SecondaryTextBrush"] =
                SystemParameters.HighContrast ? brush : brush.Color.G > 128 ? SecondaryTextOnDark : SecondaryTextOnLight;
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainViewModel oldViewModel)
        {
            oldViewModel.CloseRequested -= OnCloseRequested;
            oldViewModel.LargePreviewRequested -= OnLargePreviewRequested;
            oldViewModel.FileSelected -= OnFileSelected;
            oldViewModel.RunEnded -= OnRunEnded;
            oldViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        if (e.NewValue is MainViewModel newViewModel)
        {
            newViewModel.CloseRequested += OnCloseRequested;
            newViewModel.LargePreviewRequested += OnLargePreviewRequested;
            newViewModel.FileSelected += OnFileSelected;
            newViewModel.RunEnded += OnRunEnded;
            newViewModel.PropertyChanged += OnViewModelPropertyChanged;
            ShowRunState(newViewModel);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.IsRunning):
                ShowRunState((MainViewModel)sender!);
                break;

            case nameof(MainViewModel.HasCounts):
                // Later, when the bindings have taken the numbers.
                Dispatcher.BeginInvoke(ArrangeCounts, DispatcherPriority.Loaded);
                break;
        }
    }

    private void ShowRunState(MainViewModel viewModel)
    {
        TaskbarItem.ProgressState = viewModel.IsRunning ? TaskbarItemProgressState.Normal : TaskbarItemProgressState.None;
    }

    // The button in the taskbar flashes when the user works in another
    // application (SRS-UI-050), not in the large preview or a question.
    private void OnRunEnded(object? sender, EventArgs e)
    {
        if (!Application.Current.Windows.OfType<Window>().Any(window => window.IsActive))
        {
            TaskbarAttention.Request(this);
        }
    }

    // Files and directories dragged from the Explorer (SRS-UI-002); not
    // accepted during a run (SRS-UI-013).
    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        _isDraggedOver = e.Data.GetDataPresent(DataFormats.FileDrop) && ViewModel is { CanChangeFileList: true };
        e.Effects = _isDraggedOver ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        ShowDropHighlight();
    }

    // Also raised when the pointer goes from one part of the window to the
    // next; the event of that part follows at once.
    private void OnPreviewDragLeave(object sender, DragEventArgs e)
    {
        _isDraggedOver = false;
        Dispatcher.BeginInvoke(ShowDropHighlight, DispatcherPriority.Background);
    }

    private void ShowDropHighlight() => DropHighlight.Visibility = _isDraggedOver ? Visibility.Visible : Visibility.Collapsed;

    private void OnPreviewDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            ViewModel?.AddPaths(paths);
        }

        e.Handled = true;
        _isDraggedOver = false;
        ShowDropHighlight();
    }

    // The selection of a list view cannot be bound.
    private void OnFileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ViewModel?.SetSelectedFiles([.. FileListView.SelectedItems.Cast<FileItemViewModel>()]);
    }

    /// <summary>
    /// Shares the width of the list among its columns (SRS-UI-048): the result
    /// is always visible without scrolling; in a wide window directory and
    /// result grow together. A width that the user has given to name or
    /// directory stays, and the result takes the rest.
    /// </summary>
    private void OnFileListSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double width = ColumnsWidth;
        bool isShared = _sharedWidths == default || _sharedWidths == (NameColumn.Width, DirectoryColumn.Width);
        if (isShared)
        {
            double name = width < 520 ? 118 : 150;
            double directory = width < 520 ? 78 : Math.Floor((width - name) * 0.43);
            _sharedWidths = (name, directory);
            (NameColumn.Width, DirectoryColumn.Width) = _sharedWidths;
        }

        FitResultColumn();
    }

    private double ColumnsWidth => FileListView.ActualWidth - SystemParameters.VerticalScrollBarWidth - 8;

    private void OnColumnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GridViewColumn.ActualWidth) && FileListView.ActualWidth > 0)
        {
            FitResultColumn();
        }
    }

    // The width itself is no number when the user has fitted a column to its
    // content with a double-click on the edge of its header.
    private void FitResultColumn()
    {
        static double WidthOf(GridViewColumn column) => double.IsNaN(column.Width) ? column.ActualWidth : column.Width;
        ResultColumn.Width = Math.Max(MinResultWidth, ColumnsWidth - WidthOf(NameColumn) - WidthOf(DirectoryColumn));
    }

    private void OnFileAreaSizeChanged(object sender, SizeChangedEventArgs e) => Arrange(isNarrow: FileArea.ActualWidth < FullTextWidth);

    /// <summary>
    /// Preview, shot data and histogram side by side, or in a narrow window
    /// preview and histogram, both smaller, with the shot data below them in
    /// one line (SRS-UI-029). The controls then show shorter texts or only
    /// their symbols.
    /// </summary>
    private void Arrange(bool isNarrow)
    {
        IsNarrow = isNarrow;
        (PreviewFrame.Width, PreviewFrame.Height) = isNarrow ? (150, 100) : (210, 140);
        HistogramFrame.Height = isNarrow ? 78 : 116;
        ShotDataLines.MaxHeight = isNarrow ? 0 : double.PositiveInfinity;
        ShotDataLine.Visibility = isNarrow ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRunAreaSizeChanged(object sender, SizeChangedEventArgs e) => ArrangeCounts();

    // The counts with their words, or without them when they would not fit
    // beside the repetition and the version.
    private void ArrangeCounts()
    {
        if (ViewModel is not { HasCounts: true })
        {
            return;
        }

        HasShortCounts = false;
        RunResult.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        HasShortCounts = RunResult.DesiredSize.Width > RunArea.ActualWidth - ApplicationCommands.ActualWidth;
    }

    private void OnLanguageClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        var menu = new ContextMenu { PlacementTarget = LanguageButton, Placement = PlacementMode.Top };
        foreach (var choice in viewModel.LanguageChoices)
        {
            var item = new MenuItem { Header = choice.Text, IsCheckable = true, IsChecked = choice.Value == viewModel.Language };
            item.Click += (_, _) => viewModel.Language = choice.Value;
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    // One window at most (SRS-UI-037). As an owned window it stays above this
    // one, is minimised with it and closes with it.
    private void OnLargePreviewRequested(object? sender, EventArgs e)
    {
        if (_previewWindow is null)
        {
            _previewWindow = new PreviewWindow(ViewModel!.CreateLargePreview()) { Owner = this };
            _previewWindow.Closed += OnPreviewWindowClosed;
            _previewWindow.Show();
        }
        else if (_previewWindow.WindowState == WindowState.Minimized)
        {
            // It has no button in the taskbar with which the user could do this.
            SystemCommands.RestoreWindow(_previewWindow);
        }

        _previewWindow.Activate();
    }

    // A file selected with the arrow keys of the large preview (SRS-UI-038).
    private void OnFileSelected(object? sender, FileItemViewModel file)
    {
        FileListView.SelectedItem = file;
        FileListView.ScrollIntoView(file);
        _selectedByPreview = true;
    }

    // The keyboard focus of the file list is still on the row from which the
    // large preview was opened; it follows the selection, so that the arrow
    // keys go on from there. Not before: it would activate this window.
    private void OnPreviewWindowClosed(object? sender, EventArgs e)
    {
        _previewWindow = null;
        if (_selectedByPreview)
        {
            _selectedByPreview = false;
            Dispatcher.BeginInvoke(FocusSelectedRow, DispatcherPriority.Input);
        }
    }

    private void FocusSelectedRow()
    {
        bool isElsewhere = FocusManager.GetFocusedElement(this) is DependencyObject focused and not Window
            && focused != FileListView && ItemsControl.ContainerFromElement(FileListView, focused) is null;
        if (!IsVisible || isElsewhere || FileListView.SelectedItem is not { } file)
        {
            return;
        }

        FileListView.ScrollIntoView(file);
        FileListView.UpdateLayout();
        (FileListView.ItemContainerGenerator.ContainerFromItem(file) as ListViewItem)?.Focus();
    }

    // Closing during a run asks first (SRS-UI-014).
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (!viewModel.RequestClose())
        {
            e.Cancel = true;
        }
        else if (WindowPlacer.Read(this) is { } placement)
        {
            viewModel.StoreWindowPlacement(placement);
        }
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();
}
