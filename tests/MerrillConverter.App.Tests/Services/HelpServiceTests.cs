using System.IO;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using Xunit;

namespace MerrillConverter.App.Tests.Services;

public class HelpServiceTests
{
    // The help pages are copied beside the program file; the application
    // project passes them on to this test project's output as well.
    [Theory]
    [InlineData(UiLanguage.German, "de")]
    [InlineData(UiLanguage.English, "en")]
    public void GetStartPage_PointsAtThePageInTheBuildOutput(UiLanguage language, string folder)
    {
        string page = new HelpService(AppContext.BaseDirectory).GetStartPage(language);

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "help", folder, "index.html"), page);
        Assert.True(File.Exists(page), $"{page} is missing.");
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(page)!, "logo.svg")));
    }
}
