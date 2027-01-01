using System.Reflection;
using System.Resources;
using System.Text;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Splash;
using Xunit;

namespace MerrillConverter.App.Tests.Splash;

/// <summary>
/// TC-U-95: the application contains the splash image as Higgsfield delivered
/// it, with its marks of origin, and scales it only for the display
/// (SRS-ART-017).
/// </summary>
public sealed class SplashImageTests(ApplicationThread application)
{
    /// <summary>SHA-256 of <c>assets/original/splash.png</c> as delivered.</summary>
    private const string DeliveredSha256 = "31f5e9c479043669261a33c418717a83cee1d0c77dbd0444078c6bf8513aa832";

    [Fact]
    public void TC_U_95_ApplicationContainsTheDeliveredSplashImage()
    {
        byte[] image = ReadResource("assets/splash.png");

        Assert.Equal(DeliveredSha256, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(image)));

        // The PNG chunk caBX holds the C2PA data with the marks of origin.
        Assert.True(image.AsSpan().IndexOf("caBX"u8) > 0, "The splash image contains no C2PA data.");
        Assert.True(image.AsSpan().IndexOf(Encoding.ASCII.GetBytes("Higgsfield")) > 0, "The mark of origin of Higgsfield is missing.");
    }

    [Fact]
    public void TC_U_95_SplashWindowScalesTheImageForTheDisplay()
    {
        application.Run(() =>
        {
            var window = new SplashWindow();
            Image image = ((Grid)window.Content).Children.OfType<Image>().Single();
            var source = Assert.IsAssignableFrom<BitmapSource>(image.Source);

            // Twice the size of the window, sharp up to a display scaling of 200 % (OP-121).
            Assert.Equal((1280, 720), (source.PixelWidth, source.PixelHeight));
            Assert.Equal((640.0, 360.0), (image.Width, image.Height));
        });
    }

    private static byte[] ReadResource(string name)
    {
        Assembly assembly = typeof(SplashWindow).Assembly;
        using Stream resources = assembly.GetManifestResourceStream($"{assembly.GetName().Name}.g.resources")!;
        using var reader = new ResourceReader(resources);
        foreach (System.Collections.DictionaryEntry entry in reader)
        {
            if ((string)entry.Key != name) continue;
            using var content = new MemoryStream();
            ((Stream)entry.Value!).CopyTo(content);
            return content.ToArray();
        }

        throw new InvalidOperationException($"The application has no resource {name}.");
    }
}
