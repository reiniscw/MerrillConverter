using System.Globalization;
using System.Windows;
using System.Windows.Media.Imaging;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// Drawing tool of the Merrill Converter (WP-0.4): derives the icon file, the
/// logo images, the dialog images of the installer and the scaled splash
/// image from the images in <c>assets/</c>. It changes nothing but size and
/// file format, and for the dialog images places the logo or a section of an
/// image on a plain area (SRS-ART-013, OP-129, OP-187); it never writes into
/// its input files.
/// </summary>
internal static class Program
{
    private const string Usage = """
        Merrill Converter drawing tool: derives icon, logo and splash files from assets/.
        Changes nothing but size and file format (SRS-ART-013).

        Usage:
          MerrillConverter.DrawingTool icon <logo.svg> <icon.ico>
              Writes the icon file with the sizes 16, 24, 32, 48 and 256 pixels.
          MerrillConverter.DrawingTool logo <logo.svg> <size> <logo.png>
              Writes the logo as a PNG of size x size pixels.
          MerrillConverter.DrawingTool splash <splash.png> <width> <height> <output.png>
              Scales the splash image to width x height pixels (aspect ratio kept).
          MerrillConverter.DrawingTool place <logo.svg> <width> <height> <stripe> <size> <x> <y> <output.bmp|.png>
              Places the logo of size x size pixels, rendered as by "logo", unchanged at (x, y)
              on a plain white area of width x height pixels with a light grey stripe of
              <stripe> pixels at the left edge (0 = none): the banner of the installer
              (OP-129). Writes a 24-bit BMP or a 24-bit PNG, by the extension of the output.
          MerrillConverter.DrawingTool panel <image.png> <left> <top> <cropwidth> <cropheight> <width> <height> <panelwidth> <output.bmp|.png>
              Cuts the rectangle of cropwidth x cropheight pixels at (left, top) out of the image,
              scales it to panelwidth x height pixels (aspect ratio kept) and places it at the left
              edge of a plain white area of width x height pixels: the dialog image of the
              installer (OP-187). Output as for "place".
          MerrillConverter.DrawingTool preview <icon.ico> <size> <factor> <output.png>
              Writes the frame of the given size enlarged by repeating pixels.
          MerrillConverter.DrawingTool --verify <logo.svg> <icon.ico> [<logo.png> ...]
              Checks the icon file (and logo PNG files) against the SVG.
        """;

    [STAThread]
    private static int Main(string[] args)
    {
        // Messages in English with invariant number formats.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        try
        {
            switch (args.FirstOrDefault())
            {
                case "icon" when args.Length == 3:
                    WriteIcon(args[1], args[2]);
                    return 0;
                case "logo" when args.Length == 4:
                    WriteLogo(args[1], ParseInt(args[2]), args[3]);
                    return 0;
                case "splash" when args.Length == 5:
                    WriteSplash(args[1], ParseInt(args[2]), ParseInt(args[3]), args[4]);
                    return 0;
                case "place" when args.Length == 9:
                    WritePlaced(args[1], ParseInt(args[2]), ParseInt(args[3]), ParseInt(args[4]), ParseInt(args[5]), ParseInt(args[6]), ParseInt(args[7]), args[8]);
                    return 0;
                case "panel" when args.Length == 10:
                    WritePanel(args[1], new Int32Rect(ParseInt(args[2]), ParseInt(args[3]), ParseInt(args[4]), ParseInt(args[5])), ParseInt(args[6]), ParseInt(args[7]), ParseInt(args[8]), args[9]);
                    return 0;
                case "preview" when args.Length == 5:
                    WritePreview(args[1], ParseInt(args[2]), ParseInt(args[3]), args[4]);
                    return 0;
                case "--verify" when args.Length >= 3:
                    return Verifier.Run(args[1], args[2], args[3..]);
                default:
                    Console.Error.WriteLine(Usage);
                    return 2;
            }
        }
        catch (ToolException ex)
        {
            Console.Error.WriteLine("Error: " + ex.Message);
            return 1;
        }
    }

    private static void WriteIcon(string svgPath, string iconPath)
    {
        RefuseToOverwrite(svgPath, iconPath);
        SvgLogo logo = SvgLogo.Load(svgPath);
        IconFile.Write(iconPath, IconFile.Sizes.Select(logo.Render).ToList());
        Console.WriteLine($"Wrote {iconPath} with the sizes {string.Join(", ", IconFile.Sizes)} ({new FileInfo(iconPath).Length:N0} bytes).");
    }

    private static void WriteLogo(string svgPath, int size, string pngPath)
    {
        RefuseToOverwrite(svgPath, pngPath);
        SvgLogo logo = SvgLogo.Load(svgPath);
        Images.SavePng(logo.Render(size), pngPath);
        Console.WriteLine($"Wrote {pngPath} ({size} x {size} pixels).");
    }

    private static void WriteSplash(string sourcePath, int width, int height, string pngPath)
    {
        RefuseToOverwrite(sourcePath, pngPath);
        BitmapSource source = Images.LoadPng(sourcePath);
        Images.SavePng(SplashScaler.Scale(source, width, height), pngPath);
        Console.WriteLine($"Wrote {pngPath} ({width} x {height} pixels, from {source.PixelWidth} x {source.PixelHeight}).");
    }

    private static void WritePlaced(string svgPath, int width, int height, int stripeWidth, int size, int x, int y, string outputPath)
    {
        RefuseToOverwrite(svgPath, outputPath);
        SvgLogo logo = SvgLogo.Load(svgPath);
        BitmapSource image = PlacedLogo.Compose(logo.Render(size), width, height, stripeWidth, x, y);
        SaveDialogImage(image, outputPath);
        Console.WriteLine($"Wrote {outputPath} ({width} x {height} pixels, 24 bit, logo {size} x {size} at ({x}, {y}), stripe {stripeWidth}).");
    }

    private static void WritePanel(string sourcePath, Int32Rect crop, int width, int height, int panelWidth, string outputPath)
    {
        RefuseToOverwrite(sourcePath, outputPath);
        BitmapSource source = Images.LoadPng(sourcePath);
        SaveDialogImage(PlacedPanel.Compose(source, crop, width, height, panelWidth), outputPath);
        Console.WriteLine($"Wrote {outputPath} ({width} x {height} pixels, 24 bit, {crop.Width} x {crop.Height} pixels at ({crop.X}, {crop.Y}) of the image on {panelWidth} x {height}).");
    }

    /// <summary>Writes a 24-bit BMP or PNG file, by the extension of the path.</summary>
    private static void SaveDialogImage(BitmapSource image, string outputPath)
    {
        switch (Path.GetExtension(outputPath).ToLowerInvariant())
        {
            case ".bmp":
                Images.SaveBmp24(image, outputPath);
                break;
            case ".png":
                Images.SavePng(image, outputPath);
                break;
            default:
                throw new ToolException($"'{outputPath}': the output must be a .bmp or a .png file.");
        }
    }

    private static void WritePreview(string iconPath, int size, int factor, string pngPath)
    {
        RefuseToOverwrite(iconPath, pngPath);
        if (factor < 1 || factor > 64)
        {
            throw new ToolException($"Factor {factor} is out of range 1 to 64.");
        }

        BitmapSource frame = IconFile.DecodeFrames(iconPath).FirstOrDefault(f => f.PixelWidth == size)
            ?? throw new ToolException($"'{iconPath}' has no frame of {size} pixels.");
        Images.SavePng(Images.EnlargeNearest(frame, factor), pngPath);
        Console.WriteLine($"Wrote {pngPath} (frame {size} enlarged {factor} times).");
    }

    private static void RefuseToOverwrite(string inputPath, string outputPath)
    {
        if (string.Equals(Path.GetFullPath(inputPath), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
        {
            throw new ToolException("The output file must not be the input file.");
        }
    }

    private static int ParseInt(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value)
            ? value
            : throw new ToolException($"'{text}' is not a whole number.");
}

/// <summary>An error that ends the tool with a message.</summary>
internal sealed class ToolException(string message) : Exception(message);
