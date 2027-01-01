using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MerrillConverter.App.ViewModel;

namespace MerrillConverter.App;

/// <summary>The window with the large preview (SRS-UI-037, SRS-UI-038, SRS-UI-056).</summary>
public partial class PreviewWindow : Window
{
    /// <summary>How far a press of Ctrl and an arrow key moves the image, in device-independent pixels.</summary>
    private const double KeyStep = 80;

    private readonly LargePreviewViewModel _viewModel;

    /// <summary>Where the mouse took hold of the image, and how far it was scrolled then; null while it is not held.</summary>
    private (Point Mouse, double Horizontal, double Vertical)? _hold;

    /// <summary>Whether the actual size was chosen before the image was read; its middle is shown then.</summary>
    private bool _isCentrePending;

    public PreviewWindow(LargePreviewViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;
        InitializeComponent();
        WindowFitter.Attach(this);
        DataContext = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        LimitImage(VisualTreeHelper.GetDpi(this));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
        else if (IsActualSize && Keyboard.Modifiers == ModifierKeys.Control && e.Key is (Key.Left or Key.Right or Key.Up or Key.Down))
        {
            e.Handled = true;
            ImageView.ScrollToHorizontalOffset(ImageView.HorizontalOffset + (e.Key == Key.Left ? -KeyStep : e.Key == Key.Right ? KeyStep : 0));
            ImageView.ScrollToVerticalOffset(ImageView.VerticalOffset + (e.Key == Key.Up ? -KeyStep : e.Key == Key.Down ? KeyStep : 0));
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        LimitImage(VisualTreeHelper.GetDpi(this));
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        LimitImage(newDpi);
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LargePreviewViewModel.Image))
        {
            LimitImage(VisualTreeHelper.GetDpi(this));
            if (_isCentrePending && IsActualSize && _viewModel.LargeImage is not null)
            {
                ShowCentre();
            }
        }
    }

    private bool IsActualSize => ActualSizeButton.IsChecked == true;

    private void OnSizeChosen(object sender, RoutedEventArgs e)
    {
        // Also raised while the window is being created.
        if (!IsInitialized)
        {
            return;
        }

        ScrollBarVisibility bars = IsActualSize ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        (ImageView.HorizontalScrollBarVisibility, ImageView.VerticalScrollBarVisibility) = (bars, bars);
        LimitImage(VisualTreeHelper.GetDpi(this));
        if (IsActualSize)
        {
            ShowCentre();
        }
    }

    // The middle of the image first.
    private void ShowCentre()
    {
        _isCentrePending = _viewModel.LargeImage is null;
        ImageView.UpdateLayout();
        ImageView.ScrollToHorizontalOffset(ImageView.ScrollableWidth / 2);
        ImageView.ScrollToVerticalOffset(ImageView.ScrollableHeight / 2);
    }

    // In the actual size the image is moved with the mouse, like a sheet of paper.
    private void OnImageMouseDown(object sender, MouseButtonEventArgs e)
    {
        bool canMove = ImageView.ScrollableWidth > 0 || ImageView.ScrollableHeight > 0;
        if (canMove && e.OriginalSource == LargeImage && ImageView.CaptureMouse())
        {
            _hold = (e.GetPosition(ImageView), ImageView.HorizontalOffset, ImageView.VerticalOffset);
            ImageView.Cursor = Cursors.SizeAll;
        }
    }

    private void OnImageMouseMove(object sender, MouseEventArgs e)
    {
        if (_hold is var (mouse, horizontal, vertical))
        {
            Point now = e.GetPosition(ImageView);
            ImageView.ScrollToHorizontalOffset(horizontal + mouse.X - now.X);
            ImageView.ScrollToVerticalOffset(vertical + mouse.Y - now.Y);
        }
    }

    private void OnImageMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_hold is not null)
        {
            ImageView.ReleaseMouseCapture();
        }
    }

    private void OnImageCaptureLost(object sender, MouseEventArgs e)
    {
        _hold = null;
        ImageView.Cursor = null;
    }

    // The image is not shown larger than its own pixels; in the actual size
    // each of them is one pixel of the screen. The small preview that stands
    // in until the image has been read fills the window all the same, or takes
    // the place of the image before, so that the size does not jump.
    private void LimitImage(DpiScale dpi)
    {
        double width = _viewModel.LargeImage?.PixelWidth / dpi.DpiScaleX ?? double.PositiveInfinity;
        double height = _viewModel.LargeImage?.PixelHeight / dpi.DpiScaleY ?? double.PositiveInfinity;
        (LargeImage.MaxWidth, LargeImage.MaxHeight) = (width, height);
        if (!IsActualSize)
        {
            (LargeImage.Width, LargeImage.Height) = (double.NaN, double.NaN);
        }
        else if (_viewModel.LargeImage is not null)
        {
            (LargeImage.Width, LargeImage.Height) = (width, height);
        }
        else if (double.IsNaN(LargeImage.Width))
        {
            // Not read yet: as large as the window until then.
            (LargeImage.Width, LargeImage.Height) = (Math.Max(1, ImageView.ActualWidth), Math.Max(1, ImageView.ActualHeight));
        }
    }
}
