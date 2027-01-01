using System.IO;
using MerrillConverter.App.Services;
using MerrillConverter.App.Tests.Resources;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Files;
using Xunit;

namespace MerrillConverter.App.Tests.ViewModel;

/// <summary>
/// A run through the logic of the main window with the real conversion of
/// the library: the parts as the application puts them together, with
/// stand-ins only for the services that would show dialogs or read the
/// machine.
/// </summary>
[Collection(nameof(LanguageCollection))]
public sealed class EndToEndTests : IDisposable
{
    private readonly TemporaryFolder _target = new();

    public void Dispose() => _target.Dispose();

    [Fact]
    public async Task Run_WithRealConverter_WritesTheDngIntoTheTargetDirectory()
    {
        TestFiles.SkipUnlessPresent();
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        var dispatcher = new QueueDispatcher();
        var viewModel = new MainViewModel(
            new MemorySettingsStore(),
            new AppSettings { TargetDirectory = _target.Path },
            new StandInDialogs(),
            new StandInShotDataReader(),
            new StandInPictureReader(),
            new StandInSystemInformation(),
            new StandInHelp(),
            new StandInExplorer(),
            new FileConverter(),
            dispatcher.Dispatch);

        // Without colour noise reduction, to keep the test short.
        viewModel.ColorNoiseReduction = false;
        viewModel.AddPathsAndWait(dispatcher, [source]);
        await viewModel.StartAsync().WaitAsync(TimeSpan.FromMinutes(3), TestContext.Current.CancellationToken);
        dispatcher.RunPending();

        Assert.False(viewModel.IsRunning);
        Assert.Equal(ResultStatus.Converted, viewModel.Files[0].Result?.Status);
        Assert.Equal(1, viewModel.ConvertedCount);
        string dng = Path.Combine(_target.Path, Path.GetFileNameWithoutExtension(source) + ".dng");
        Assert.True(File.Exists(dng), $"{dng} is missing.");
        Assert.True(new FileInfo(dng).Length > 1_000_000);
        Assert.Equal([Path.GetFileName(dng)], Directory.GetFiles(_target.Path).Select(Path.GetFileName));
    }
}
