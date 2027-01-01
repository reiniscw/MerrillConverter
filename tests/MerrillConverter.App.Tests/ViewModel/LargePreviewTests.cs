using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.Tests.Resources;
using MerrillConverter.App.ViewModel;
using Xunit;

namespace MerrillConverter.App.Tests.ViewModel;

/// <summary>TC-U-109: the logic of the window with the large preview (SRS-UI-037, SRS-UI-038, SRS-UI-040).</summary>
[Collection(nameof(LanguageCollection))]
public sealed class LargePreviewTests : IDisposable
{
    private readonly UiLanguage _previousLanguage = Texts.Language;
    private readonly TemporaryFolder _folder = new();
    private readonly StandInPictureReader _pictures = new();
    private readonly StandInShotDataReader _shotData = new();
    private readonly StandInConverter _converter = new();
    private readonly QueueDispatcher _dispatcher = new();
    private readonly MainViewModel _main;

    public LargePreviewTests()
    {
        Texts.Language = UiLanguage.English;
        _main = new MainViewModel(
            new MemorySettingsStore(), new AppSettings(), new StandInDialogs(), _shotData, _pictures,
            new StandInSystemInformation(), new StandInHelp(), new StandInExplorer(), _converter, _dispatcher.Dispatch)
        {
            PictureDelay = TimeSpan.Zero,
        };
    }

    public void Dispose()
    {
        _converter.Release();
        Texts.Language = _previousLanguage;
        _folder.Dispose();
    }

    [Fact]
    public void TC_U_109_OpenCommand_IsAvailableWithASelection_AndAsksTheWindow()
    {
        int requests = 0;
        _main.LargePreviewRequested += (_, _) => requests++;
        AddShots("a.x3f");
        Assert.False(_main.OpenLargePreviewCommand.CanExecute(null));

        _main.SetSelectedFiles([_main.Files[0]]);
        Assert.True(_main.OpenLargePreviewCommand.CanExecute(null));
        _main.OpenLargePreviewCommand.Execute(null);

        Assert.Equal(1, requests);
    }

    // The small preview stands in until the large image has been read.
    [Fact]
    public void TC_U_109_SmallPreview_IsShownUntilTheLargeOneHasBeenRead()
    {
        string path = AddShots("a.x3f")[0];
        _main.SetSelectedFiles([_main.Files[0]]);
        WaitFor(() => _main.Preview is not null);
        _pictures.Hold(path);

        using LargePreviewViewModel large = _main.CreateLargePreview();
        Assert.Equal("a.x3f \u2013 Preview", large.Title);
        Assert.Same(_pictures.Previews[path], large.Image);
        Assert.Null(large.LargeImage);

        _pictures.Release(path);
        WaitFor(() => large.LargeImage is not null);
        Assert.Same(_pictures.LargePreviews[path], large.Image);
        Assert.False(large.IsUnavailable);
    }

    // The arrow keys select the file before and the one after in the list;
    // the main window follows. At both ends nothing happens.
    [Fact]
    public void TC_U_109_PreviousAndNext_SelectTheNeighbourInTheFileList()
    {
        string[] paths = AddShots("a.x3f", "b.x3f", "c.x3f");
        var selected = new List<string>();
        _main.FileSelected += (_, file) =>
        {
            selected.Add(file.Name);

            // The file list reports the new selection back.
            _main.SetSelectedFiles([file]);
        };
        _main.SetSelectedFiles([_main.Files[1], _main.Files[2]]);
        using LargePreviewViewModel large = _main.CreateLargePreview();

        large.PreviousCommand.Execute(null);
        Assert.Equal([_main.Files[0]], _main.SelectedFiles);
        Assert.StartsWith("a.x3f", large.Title);
        Assert.False(large.PreviousCommand.CanExecute(null));
        large.PreviousCommand.Execute(null);
        Assert.Equal([_main.Files[0]], _main.SelectedFiles);
        WaitFor(() => large.LargeImage == _pictures.LargePreviews[paths[0]]);

        large.NextCommand.Execute(null);
        large.NextCommand.Execute(null);
        Assert.Equal([_main.Files[2]], _main.SelectedFiles);
        Assert.False(large.NextCommand.CanExecute(null));
        large.NextCommand.Execute(null);
        WaitFor(() => large.LargeImage == _pictures.LargePreviews[paths[2]]);

        Assert.Equal(["a.x3f", "b.x3f", "c.x3f"], selected);

        // The shot data are read once per file, not twice.
        // Those of a file that is left at once need not be read at all.
        WaitFor(() => _shotData.Calls.Contains(paths[2]));
        Assert.All(_shotData.Calls.GroupBy(path => path), calls => Assert.True(calls.Count() <= (calls.Key == paths[1] ? 2 : 1)));
    }

    // A late image of the file before never takes the place of the new one.
    [Fact]
    public void TC_U_109_SelectionInTheMainWindow_IsFollowed_LateImagesAreDropped()
    {
        string[] paths = AddShots("a.x3f", "b.x3f");
        _pictures.Hold(paths[0]);
        _main.SetSelectedFiles([_main.Files[0]]);
        using LargePreviewViewModel large = _main.CreateLargePreview();
        Assert.True(SpinWait.SpinUntil(() => _pictures.Calls.Any(call => call.Kind == "large"), TimeSpan.FromSeconds(10)));

        _main.SetSelectedFiles([_main.Files[1]]);
        WaitFor(() => large.LargeImage is not null);
        _pictures.Release(paths[0]);
        Assert.True(SpinWait.SpinUntil(() => _pictures.Returned == _pictures.Calls.Count, TimeSpan.FromSeconds(10)));
        Thread.Sleep(50);
        _dispatcher.RunPending();

        Assert.Same(_pictures.LargePreviews[paths[1]], large.Image);
        Assert.StartsWith("b.x3f", large.Title);
    }

    [Theory]
    [InlineData(UiLanguage.English, "Preview cannot be read")]
    [InlineData(UiLanguage.German, "Vorschaubild nicht lesbar")]
    public void TC_U_109_ImageThatCannotBeRead_GivesAMessage(UiLanguage language, string expected)
    {
        Texts.Language = language;
        string[] paths = AddShots("a.x3f", "b.x3f");
        _pictures.LargePreviews.Remove(paths[0]);
        _main.SetSelectedFiles([_main.Files[0]]);
        using LargePreviewViewModel large = _main.CreateLargePreview();

        WaitFor(() => large.IsUnavailable);
        Assert.Equal(expected, large.UnavailableText);
        Assert.Null(large.Image);

        large.NextCommand.Execute(null);
        Assert.False(large.IsUnavailable);
        WaitFor(() => large.LargeImage is not null);
    }

    [Fact]
    public void TC_U_109_NoSelection_ShowsNothing_AndAClosedWindowNoLongerFollows()
    {
        AddShots("a.x3f", "b.x3f");
        _main.SetSelectedFiles([_main.Files[0]]);
        LargePreviewViewModel large = _main.CreateLargePreview();
        WaitFor(() => large.LargeImage is not null && _main.Preview is not null);

        _main.SetSelectedFiles([]);
        Assert.Null(large.Image);
        Assert.False(large.IsUnavailable);
        Assert.Equal("Preview", large.Title);
        Assert.False(large.PreviousCommand.CanExecute(null) || large.NextCommand.CanExecute(null));

        large.Dispose();
        _main.SetSelectedFiles([_main.Files[1]]);
        WaitFor(() => _main.Preview is not null);
        Assert.Equal("Preview", large.Title);
        Assert.Single(_pictures.Calls, call => call.Kind == "large");
    }

    [Fact]
    public async Task TC_U_109_DuringARun_TheLargePreviewIsAvailable()
    {
        AddShots("a.x3f", "b.x3f");
        _main.SetSelectedFiles([_main.Files[0]]);
        _converter.Hold();
        Task run = _main.StartAsync();
        Assert.True(_main.OpenLargePreviewCommand.CanExecute(null));
        using LargePreviewViewModel large = _main.CreateLargePreview();
        large.NextCommand.Execute(null);
        WaitFor(() => large.LargeImage is not null);
        Assert.True(_main.IsRunning);

        _converter.Release();
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.Equal(2, _main.ConvertedCount);
    }

    private string[] AddShots(params string[] names)
    {
        string[] paths = [.. names.Select(name => Path.Combine(_folder.Path, name))];
        foreach (string path in paths)
        {
            File.WriteAllBytes(path, []);
            _pictures.Previews[path] = Image();
            _pictures.LargePreviews[path] = Image();
        }

        _main.AddPathsAndWait(_dispatcher, paths);
        return paths;
    }

    private static BitmapSource Image()
    {
        BitmapSource image = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new byte[3], 3);
        image.Freeze();
        return image;
    }

    private void WaitFor(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(
        () =>
        {
            _dispatcher.RunPending();
            return condition();
        },
        TimeSpan.FromSeconds(10)));
}
