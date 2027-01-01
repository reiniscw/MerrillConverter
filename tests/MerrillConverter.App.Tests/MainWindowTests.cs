using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.Tests.Resources;
using MerrillConverter.App.Tests.ViewModel;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Histogram;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.App.Tests;

/// <summary>
/// TC-U-102, TC-U-109 and TC-U-110: the arrangement of the main window
/// (SRS-UI-006, SRS-UI-029, SRS-UI-032), its context menu (SRS-UI-039) and the
/// window with the large preview (SRS-UI-037). The window is laid out with the theme of the application but
/// not shown, so that nothing appears on the screen.
/// </summary>
[Collection(nameof(LanguageCollection))]
public sealed partial class MainWindowTests : IDisposable
{
    /// <summary>What the frame and the title bar of a window take of its size at a display scaling of 100 %.</summary>
    private const double FrameWidth = 16, FrameHeight = 39;

    private readonly ApplicationThread _application;
    private readonly TemporaryFolder _folder = new();
    private QueueDispatcher? _dispatcher;
    private StandInConverter? _converter;
    private readonly UiLanguage _previousLanguage = Texts.Language;

    public MainWindowTests(ApplicationThread application) => _application = application;

    public void Dispose()
    {
        Texts.Language = _previousLanguage;
        _folder.Dispose();
    }

    // A screen reader finds the histogram with its name and its description.
    [Fact]
    public void Histogram_HasANameForScreenReaders()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, _, _) = CreateWindow(1040, 680);
            AutomationPeer? peer = UIElementAutomationPeer.CreatePeerForElement((UIElement)window.FindName("HistogramDiagram"));

            Assert.NotNull(peer);
            Assert.Equal(AutomationControlType.Image, peer.GetAutomationControlType());
            Assert.Equal(Texts.Get("Histogram_Name"), peer.GetName());
            Assert.Equal(Texts.Get("Histogram_Description"), peer.GetHelpText());
        });
    }

    [Theory]
    [InlineData(1040, 680, UiLanguage.German)]
    [InlineData(1040, 680, UiLanguage.English)]
    [InlineData(760, 620, UiLanguage.German)]
    [InlineData(760, 620, UiLanguage.English)]
    public void TC_U_102_BeforeARun_AllPartsAndAtLeastThreeRowsAreVisible(double width, double height, UiLanguage language)
    {
        Texts.Language = language;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(width, height);
            Assert.NotNull(viewModel.Preview);
            Assert.NotNull(viewModel.Histogram);

            // The size of the texts that the user sees (see ApplicationThread).
            Assert.Equal(14, ((TextBlock)window.FindName("TargetDirectoryLine")).FontSize);

            Rect visible = new(root.RenderSize);
            var list = (ListView)window.FindName("FileListView");
            List<Rect> rows = [.. Rows(list).Select(row => Bounds(row, root))];
            Assert.All(rows, row => Assert.Equal(24, row.Height, 0.01));
            Assert.All(rows.Zip(rows.Skip(1)), pair => Assert.Equal(pair.First.Bottom, pair.Second.Top, 0.01));

            // The part of the list below its column headers.
            var viewport = Bounds(Descendants<ScrollContentPresenter>(list).Last(presenter => Descendants<ListViewItem>(presenter).Any()), root);
            // In a narrow window the columns are wider than the list, which then scrolls sideways.
            int complete = rows.Count(row => row.Top >= viewport.Top - 0.01 && row.Bottom <= viewport.Bottom + 0.01);
            Assert.True(complete >= 3, $"Only {complete} rows are visible.");

            Rect card = Bounds((FrameworkElement)window.FindName("SelectedFileCard"), root);
            Assert.True(visible.Contains(card), $"The area {card} exceeds the window {visible}.");
            Assert.True(card.Top >= Bounds(list, root).Bottom);
            Rect preview = Bounds((FrameworkElement)window.FindName("PreviewFrame"), root);
            Rect diagram = Bounds((FrameworkElement)window.FindName("HistogramFrame"), root);
            Rect share = Bounds((FrameworkElement)window.FindName("SaturatedShareLine"), root);
            var shotData = (FrameworkElement)window.FindName(window.IsNarrow ? "ShotDataLine" : "ShotDataLines");
            TextBlock[] values = [.. Descendants<TextBlock>(shotData).Where(text => text.ActualHeight > 0)];
            Assert.Equal(window.IsNarrow ? 1 : 6, values.Length);
            Assert.All(values, text => Assert.NotEqual("", text.Text));
            foreach (Rect part in values.Select(text => Bounds(text, root)).Concat([preview, diagram, share]))
            {
                Assert.True(card.Contains(part) && part.Width > 0 && part.Height > 0, $"{part} is not completely inside {card}.");
            }

            // The parts do not cover each other.
            Rect lines = Bounds(shotData, root);
            Assert.False(Overlap(preview, diagram) || Overlap(preview, lines) || Overlap(diagram, lines) || Overlap(share, lines));

            // The line below the histogram is not cut off.
            var shareText = (TextBlock)window.FindName("SaturatedShareLine");
            var unlimited = new TextBlock { Text = shareText.Text, FontSize = shareText.FontSize, FontFamily = shareText.FontFamily };
            unlimited.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(unlimited.DesiredSize.Width <= share.Width, $"'{shareText.Text}' needs {unlimited.DesiredSize.Width}, it has {share.Width}.");

            // All options are visible without scrolling (SRS-UI-006).
            var options = (ScrollViewer)window.FindName("OptionsView");
            Assert.Equal(8, Descendants<CheckBox>(options).Count());
            Assert.True(options.ExtentHeight <= options.ViewportHeight, $"The options need {options.ExtentHeight}, they have {options.ViewportHeight}.");
        });
    }

    [Theory]
    [InlineData(1040, 680)]
    [InlineData(760, 620)]
    public void TC_U_102_AfterARun_AllRowsAre24High(double width, double height)
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(width, height, withResults: true);

            ListViewItem[] rows = [.. Rows((ListView)window.FindName("FileListView"))];
            Assert.True(rows.Length >= 4);
            for (int i = 0; i < rows.Length; i++)
            {
                var item = (FileItemViewModel)rows[i].DataContext;
                Assert.NotNull(item.Result);
                Assert.Equal(24, rows[i].ActualHeight, 0.01);
                if (i > 0) Assert.Equal(Bounds(rows[i - 1], root).Bottom, Bounds(rows[i], root).Top, 0.01);
            }

            Assert.Contains(rows, row => ((FileItemViewModel)row.DataContext).Result!.Status == ResultStatus.Skipped);
            Assert.True(viewModel.HasCounts);
        });
    }

    // Without a selection there is neither preview nor histogram (SRS-UI-031);
    // the list keeps its height, so that a click does not move it.
    [Fact]
    public void WithoutSelection_NeitherPreviewNorHistogramIsShown_AndTheListKeepsItsHeight()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(1040, 680);
            var list = (ListView)window.FindName("FileListView");
            double height = list.ActualHeight;
            Assert.Equal(Visibility.Visible, ((FrameworkElement)window.FindName("PreviewFrame")).Visibility);

            viewModel.SetSelectedFiles([]);
            Arrange(root);

            Assert.Equal(Visibility.Hidden, ((FrameworkElement)window.FindName("PreviewFrame")).Visibility);
            Assert.Equal(Visibility.Hidden, ((FrameworkElement)window.FindName("HistogramPanel")).Visibility);
            Assert.Equal(height, list.ActualHeight, 0.5);
        });
    }

    // All controls are visible and do not cover each other, also with failed
    // files to repeat; at least three rows of the list stay visible.
    [Theory]
    [InlineData(1040, 680, UiLanguage.German)]
    [InlineData(1040, 680, UiLanguage.English)]
    [InlineData(760, 620, UiLanguage.German)]
    [InlineData(760, 620, UiLanguage.English)]
    public void TC_U_110_AfterARun_AllControlsAreVisible(double width, double height, UiLanguage language)
    {
        Texts.Language = language;
        _application.Run(() =>
        {
            var (window, root, _) = CreateWindow(width, height, withResults: true);
            Rect visible = new(root.RenderSize);
            Button[] buttons = [.. Descendants<Button>(root).Where(button => button.IsVisible || button.ActualWidth > 0)];
            foreach (string name in new[] { "ShowDngFileButton", "PreviewButton", "TargetDirectoryButton", "OpenTargetDirectoryButton", "StartSelectedButton", "RetryButton", "LanguageButton" })
            {
                var button = (Button)window.FindName(name);
                Assert.Contains(button, buttons);
                Assert.True(button.IsEnabled, $"{name} is not available.");
            }

            Rect[] places = [.. buttons.Select(button => Bounds(button, root)), Bounds((FrameworkElement)window.FindName("Counts"), root)];
            visible.Inflate(0.01, 0.01);
            Assert.All(places, place => Assert.True(visible.Contains(place) && place.Width > 0 && place.Height > 0, $"{place} exceeds {visible}."));
            for (int i = 0; i < places.Length; i++)
            {
                for (int k = 0; k < i; k++) Assert.False(Overlap(places[i], places[k]), $"{places[i]} covers {places[k]}.");
            }

            // No text of a button is cut off, except the path of the target directory
            // and the texts that a narrow window leaves out, which have no width.
            var path = (TextBlock)window.FindName("TargetDirectoryLine");
            Assert.All(buttons.SelectMany(Descendants<TextBlock>).Where(text => text.Text.Length > 0 && text.ActualWidth > 0 && text != path && VisualTreeHelper.GetParent(text) is not AccessText { Width: 0 }), text =>
                Assert.True(text.ActualWidth <= text.DesiredSize.Width + 0.5 && text.DesiredSize.Width <= ((FrameworkElement)VisualTreeHelper.GetParent(text)).ActualWidth + 0.5, $"'{text.Text}' is cut off."));

            var list = (ListView)window.FindName("FileListView");
            var viewport = Bounds(Descendants<ScrollContentPresenter>(list).Last(presenter => Descendants<ListViewItem>(presenter).Any()), root);
            int complete = Rows(list).Select(row => Bounds(row, root)).Count(row => row.Top >= viewport.Top - 0.01 && row.Bottom <= viewport.Bottom + 0.01);
            Assert.True(complete >= 3, $"Only {complete} rows are visible.");
            var options = (ScrollViewer)window.FindName("OptionsView");

            Assert.True(options.ExtentHeight <= options.ViewportHeight, $"The options need {options.ExtentHeight}, they have {options.ViewportHeight}.");
        });
    }

    // The context menu has the same commands as the controls, so that both
    // are available under the same conditions (SRS-UI-039).
    [Fact]
    public void TC_U_110_ContextMenu_HasTheCommandsOfTheControls()
    {
        Texts.Language = UiLanguage.German;
        _application.Run(() =>
        {
            var (window, _, viewModel) = CreateWindow(1040, 680, withResults: true);
            var list = (ListView)window.FindName("FileListView");
            ContextMenu menu = list.ContextMenu;

            // What Windows Presentation Foundation does when the menu opens.
            menu.PlacementTarget = list;
            menu.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.Same(viewModel, menu.DataContext);
            MenuItem[] items = [.. menu.Items.OfType<MenuItem>()];

            Assert.Equal(
                [viewModel.StartSelectedCommand, viewModel.ShowDngFileCommand, viewModel.OpenLargePreviewCommand, viewModel.RemoveSelectedCommand],
                items.Select(item => item.Command));
            Assert.Equal(
                ["Auswahl konvertieren", "DNG-Datei im Explorer zeigen", "Vorschaubild groß anzeigen", "Auswahl entfernen"],
                items.Select(item => (string)item.Header));
            Assert.All(items, item => Assert.True(item.IsEnabled));
            foreach ((string name, int index) in new[] { ("StartSelectedButton", 0), ("ShowDngFileButton", 1), ("PreviewButton", 2) })
            {
                Assert.Same(items[index].Command, ((Button)window.FindName(name)).Command);
            }

            viewModel.SetSelectedFiles([viewModel.Files[1], viewModel.Files[3]]);
            Assert.All(items, item => Assert.True(item.IsEnabled));

            // During a run: the Explorer for a file that has its result, and the large preview.
            _converter!.Hold();
            Task run = viewModel.StartSelectedAsync();
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    _dispatcher!.RunPending();
                    return viewModel.Files[3].Result is not null;
                },
                TimeSpan.FromSeconds(10)));
            viewModel.SetSelectedFiles([viewModel.Files[3]]);
            Assert.Equal([false, true, true, false], items.Select(item => item.IsEnabled));
            _converter.Release();
            Assert.True(run.Wait(TimeSpan.FromSeconds(10)));
            _dispatcher!.RunPending();

            viewModel.SetSelectedFiles([]);
            Assert.All(items, item => Assert.False(item.IsEnabled));
        });
    }

    // Without failed and cancelled files there is no control to repeat them.
    [Fact]
    public void TC_U_110_NothingToRepeat_TheControlIsNotShown()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, _, _) = CreateWindow(1040, 680);
            Assert.Equal(Visibility.Collapsed, ((Button)window.FindName("RetryButton")).Visibility);
        });
    }

    // The whole image, undistorted, as large as the window allows, but not
    // larger than its own pixels.
    [Theory]
    [InlineData(4704, 3136, 1000, 700, 1000, 666.67)]
    [InlineData(3136, 4704, 1000, 700, 466.67, 700)]
    [InlineData(300, 200, 1000, 700, 300, 200)]
    [InlineData(4704, 3136, 300, 500, 300, 200)]
    public void TC_U_109_LargePreview_FillsTheWindowButKeepsItsPixels(
        int pixelWidth, int pixelHeight, double width, double height, double expectedWidth, double expectedHeight)
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (_, _, viewModel) = CreateWindow(1040, 680, large: (pixelWidth, pixelHeight));
            LargePreviewViewModel large = viewModel.CreateLargePreview();
            var window = new PreviewWindow(large);
            WaitForLargePreview(large);
            double scaling = VisualTreeHelper.GetDpi(window).DpiScaleX;
            var root = (FrameworkElement)window.Content;
            var view = (ScrollViewer)window.FindName("ImageView");
            (view.Width, view.Height) = (width / scaling, height / scaling);
            Arrange(root);

            var image = (Image)window.FindName("LargeImage");
            Assert.Equal(expectedWidth / scaling, image.ActualWidth, 0.1);
            Assert.Equal(expectedHeight / scaling, image.ActualHeight, 0.1);
            Assert.Equal(Visibility.Collapsed, ((FrameworkElement)window.FindName("Message")).Visibility);
            window.Close();
        });
    }

    // Left and right go through the list, Esc closes the window, which then
    // no longer follows the main window; an unreadable image gives a message.
    [Fact]
    public void TC_U_109_Keys_GoThroughTheListAndCloseTheWindow()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (_, _, viewModel) = CreateWindow(1040, 680, large: (300, 200));
            LargePreviewViewModel large = viewModel.CreateLargePreview();
            var window = new PreviewWindow(large);
            IntPtr handle = new WindowInteropHelper(window).EnsureHandle();
            bool closed = false;
            window.Closed += (_, _) => closed = true;
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            void Press(Key key) => window.RaiseEvent(
                new KeyEventArgs(Keyboard.PrimaryDevice, HwndSource.FromHwnd(handle)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });

            Press(Key.Right);
            Assert.Equal([viewModel.Files[2]], viewModel.SelectedFiles);
            Assert.StartsWith(viewModel.Files[2].Name, window.Title);
            WaitForLargePreview(large);
            Arrange((FrameworkElement)window.Content);
            Assert.Equal(Visibility.Visible, ((FrameworkElement)window.FindName("Message")).Visibility);
            Press(Key.Left);
            Press(Key.Left);
            Press(Key.Left);
            Assert.Equal([viewModel.Files[0]], viewModel.SelectedFiles);

            Press(Key.Escape);
            Assert.True(closed);
            viewModel.SetSelectedFiles([viewModel.Files[5]]);
            Assert.StartsWith(viewModel.Files[0].Name, large.Title);
        });
    }

    // The windows are really shown: one window only, also when it is minimised;
    // the file list follows the arrow keys with its selection and its focus;
    // the main window closes the large preview.
    [Fact]
    public void TC_U_109_ShownWindows_WorkTogether()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (window, root, viewModel) = CreateWindow(1040, 680, large: (300, 200));
            (root.Width, root.Height) = (double.NaN, double.NaN);
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.Show();
            var list = (ListView)window.FindName("FileListView");
            list.SelectedItem = viewModel.Files[1];
            Settle();
            ((ListViewItem)list.ItemContainerGenerator.ContainerFromItem(viewModel.Files[1])).Focus();

            viewModel.OpenLargePreviewCommand.Execute(null);
            PreviewWindow preview = Assert.IsType<PreviewWindow>(Assert.Single(window.OwnedWindows));
            preview.WindowState = WindowState.Minimized;
            Settle();
            viewModel.OpenLargePreviewCommand.Execute(null);
            Assert.Same(preview, Assert.Single(window.OwnedWindows));
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    Settle();
                    return preview.WindowState == WindowState.Normal;
                },
                TimeSpan.FromSeconds(5)));

            var large = (LargePreviewViewModel)preview.DataContext;
            for (int i = 0; i < 18; i++) large.NextCommand.Execute(null);
            Assert.Equal([viewModel.Files[19]], list.SelectedItems.Cast<FileItemViewModel>());
            preview.Close();
            Settle();
            var focused = Assert.IsType<ListViewItem>(FocusManager.GetFocusedElement(window));
            Assert.Same(viewModel.Files[19], focused.DataContext);

            // It can be opened again, and the main window closes it.
            viewModel.OpenLargePreviewCommand.Execute(null);
            Window second = Assert.Single(window.OwnedWindows.Cast<Window>());
            Assert.NotSame(preview, second);
            bool closed = false;
            second.Closed += (_, _) => closed = true;
            window.Close();
            Settle();
            Assert.True(closed);
        });
    }

    [Fact]
    public void TC_U_111_MousePointer_ShowsThatTheExplorerIsBeingOpened()
    {
        Texts.Language = UiLanguage.English;
        _application.Run(() =>
        {
            var (_, root, viewModel) = CreateWindow(1040, 680, withResults: true);
            Assert.Null(root.Cursor);

            // The end is reported only when the dispatcher of the test runs.
            viewModel.OpenTargetDirectoryCommand.Execute(null);
            Assert.Equal(Cursors.AppStarting, root.Cursor);

            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    _dispatcher!.RunPending();
                    return !viewModel.IsOpeningExplorer;
                },
                TimeSpan.FromSeconds(10)));
            Assert.Null(root.Cursor);
        });
    }

    private void WaitForLargePreview(LargePreviewViewModel large) => Assert.True(SpinWait.SpinUntil(
        () =>
        {
            _dispatcher!.RunPending();
            return large.LargeImage is not null || large.IsUnavailable;
        },
        TimeSpan.FromSeconds(10)));

    /// <summary>The main window with 20 files, the second of them selected, laid out for a window of the given size.</summary>
    private (MainWindow Window, FrameworkElement Root, MainViewModel ViewModel) CreateWindow(double width, double height, bool withResults = false, (int Width, int Height)? large = null)
    {
        var shotData = new StandInShotDataReader();
        var pictures = new StandInPictureReader();
        var converter = _converter = new StandInConverter();
        var dispatcher = _dispatcher = new QueueDispatcher();
        string target = Path.Combine(_folder.Path, "DNG");
        Directory.CreateDirectory(target);
        var paths = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            string path = Path.Combine(_folder.Path, $"SDIM{i:0000}.X3F");
            File.WriteAllBytes(path, []);
            paths.Add(path);
            // Every fourth file is skipped, every fourth fails.
            if (i % 4 == 3) File.WriteAllBytes(Path.Combine(target, $"SDIM{i:0000}.dng"), []);
            if (i % 4 == 2) converter.Results[Path.GetFileName(path)] = ConversionResult.Failed(CauseCode.NotAnX3fFile);
        }

        // The longest camera name, a zoom lens and the longest text of the share.
        shotData.ShotData[paths[1]] = new PropertyList(
        [
            new("CAMMODEL", "SIGMA DP2 Merrill"), new("LENSFRANGE", "17 to 50"), new("LENSARANGE", "2.8 to 22"),
            new("SH_DESC", "1/1250"), new("AP_DESC", "11.0"), new("ISO", "6400"),
        ]);
        BitmapSource preview = BitmapSource.Create(1176, 784, 96, 96, PixelFormats.Bgr24, null, new byte[1176 * 3 * 784], 1176 * 3);
        preview.Freeze();
        pictures.Previews[paths[1]] = preview;
        if (large is { } size)
        {
            BitmapSource image = BitmapSource.Create(size.Width, size.Height, 96, 96, PixelFormats.Gray8, null, new byte[size.Width * size.Height], size.Width);
            image.Freeze();
            pictures.LargePreviews[paths[1]] = image;
        }

        long[] curve = [.. Enumerable.Range(0, RawHistogram.ClassCount).Select(i => (long)i)];
        pictures.Histograms[paths[1]] = new RawHistogram(curve, curve, curve, curve, 0.00001);

        var viewModel = new MainViewModel(
            new MemorySettingsStore(), new AppSettings { TargetDirectory = withResults ? target : null }, new StandInDialogs(), shotData, pictures,
            new StandInSystemInformation(), new StandInHelp(), new StandInExplorer(), converter, dispatcher.Dispatch);
        viewModel.AddPathsAndWait(dispatcher, paths);
        viewModel.SetSelectedFiles([viewModel.Files[1]]);
        Assert.True(SpinWait.SpinUntil(() => dispatcher.PendingCount == 3, TimeSpan.FromSeconds(10)));
        if (withResults) viewModel.StartAsync().Wait(TimeSpan.FromSeconds(10));
        dispatcher.RunPending();

        var window = new MainWindow { DataContext = viewModel };
        var root = (FrameworkElement)window.Content;
        root.Width = width - FrameWidth - root.Margin.Left - root.Margin.Right;
        root.Height = height - FrameHeight - root.Margin.Top - root.Margin.Bottom;
        Arrange(root);
        return (window, root, viewModel);
    }

    private static void Arrange(FrameworkElement root)
    {
        // Twice: the arrangement below the list follows the first layout, and
        // the bindings are updated in between.
        for (int i = 0; i < 3; i++)
        {
            root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            root.Arrange(new Rect(root.DesiredSize));
            root.UpdateLayout();
            root.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }

    private static IEnumerable<ListViewItem> Rows(ListView list) =>
        Descendants<ListViewItem>(list).OrderBy(list.ItemContainerGenerator.IndexFromContainer);

    private static Rect Bounds(FrameworkElement element, FrameworkElement root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    private static bool Overlap(Rect first, Rect second)
    {
        first.Intersect(second);
        return !first.IsEmpty && first.Width > 0.01 && first.Height > 0.01;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) yield return match;
            foreach (T descendant in Descendants<T>(child)) yield return descendant;
        }
    }
}
