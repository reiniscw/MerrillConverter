// Feasibility prototype - not production code.
//
// Usage: MerrillProto <file-or-folder>... [-o <output folder>] [--info] [--probe col,row]...
//
//   --info        Print the metadata of each file instead of converting it.
//   --probe       Print the values of a small patch at this position of the active area.
//   --diag        Print intermediate values.
//   --no-gain     Leave out the border correction (vignetting and colour cast).
//   --bake-gain   Store the border correction in the pixel data instead of a DNG gain map.
//   --right-dark-columns   Include the right dark columns in the black level.
//   --no-color-shading   Leave out the border correction of red and blue from "ColorShadingFactor".
//   --compare     Compare the raw data with <name>.embedded.bmp, a reduced copy of the camera JPEG.
//   --no-denoise  Leave out the colour noise reduction.
//   --denoise-strength <h>   Strength of the colour noise reduction (default 100).
//   --no-shadow-desaturation   Leave the colour of deep shadows as it is.
//   --color-mode  Put the matrix of the colour mode of the shot into the colour conversion.
//   --dump <name> Print all values of one CAMF matrix instead of converting.
//   --no-saturation-map   Leave the pixels that the camera lists as saturated as they are.
//   --no-camera-tone-curve   Leave out the tone curve of the camera JPEG; the raw converter then uses its own.
//   --highlight-desaturation   Move very bright colours towards white, as the camera JPEG does.
//   --compression <none|jpeg|deflate>   Compression of the raw data (default jpeg = lossless JPEG).
//   --jpeg-predictor <n>   Test aid: predictor of the lossless JPEG compression (1, 2, 4 or 7; default 1).
//   --deflate-level <fastest|optimal|smallest>, --deflate-no-predictor   Test aids for Deflate.
//   --no-shot-data   Leave out the shot data (EXIF).
//   --no-preview  Leave out the embedded preview images.
//   --simulate-white-balance <name>   Test aid: store the white balance of another camera setting
//                 (e.g. Sunlight, Incandescent) in the DNG, as if it had been changed in the raw converter.

using System.Diagnostics;
using System.Globalization;
using MerrillProto;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var inputs = new List<string>();
string? outputFolder = null;
bool infoOnly = false;
var probes = new List<(int Col, int Row)>();
string gainMode = "map";
bool compare = false;
bool denoise = true;
bool desaturateShadows = true;
string? dump = null;
bool saturationMap = true;
bool desaturateHighlights = false;
string? simulatedWhiteBalance = null;
bool shotData = true;
bool previews = true;

for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "-o" && i + 1 < args.Length) outputFolder = args[++i];
    else if (args[i] == "--info") infoOnly = true;
    else if (args[i] == "--diag") Processor.Diagnostics = true;
    else if (args[i] == "--no-gain") gainMode = "none";
    else if (args[i] == "--bake-gain") gainMode = "bake";
    else if (args[i] == "--right-dark-columns") Processor.UseRightDarkColumns = true;
    else if (args[i] == "--compare") compare = true;
    else if (args[i] == "--no-color-shading") SpatialGain.ApplyColorShadingFactor = false;
    else if (args[i] == "--no-denoise") denoise = false;
    else if (args[i] == "--no-shadow-desaturation") desaturateShadows = false;
    else if (args[i] == "--color-mode") Processor.ApplyColorMode = true;
    else if (args[i] == "--dump" && i + 1 < args.Length) dump = args[++i];
    else if (args[i] == "--no-saturation-map") saturationMap = false;
    else if (args[i] == "--highlight-desaturation") desaturateHighlights = true;
    else if (args[i] == "--simulate-white-balance" && i + 1 < args.Length) simulatedWhiteBalance = args[++i];
    else if (args[i] == "--no-camera-tone-curve") DngWriter.CameraToneCurve = false;
    else if (args[i] == "--no-shot-data") shotData = false;
    else if (args[i] == "--no-preview") previews = false;
    else if (args[i] == "--compression" && i + 1 < args.Length)
        DngWriter.Compression = args[++i] switch
        {
            "none" => RawCompression.None,
            "jpeg" => RawCompression.LosslessJpeg,
            "deflate" => RawCompression.Deflate,
            var other => throw new ArgumentException($"Unknown compression '{other}'."),
        };
    else if (args[i] == "--jpeg-predictor" && i + 1 < args.Length) LosslessJpeg.Predictor = int.Parse(args[++i]);
    else if (args[i] == "--deflate-no-predictor") DngWriter.DeflatePredictor = false;
    else if (args[i] == "--deflate-level" && i + 1 < args.Length)
        DngWriter.DeflateLevel = args[++i] switch
        {
            "fastest" => System.IO.Compression.CompressionLevel.Fastest,
            "smallest" => System.IO.Compression.CompressionLevel.SmallestSize,
            _ => System.IO.Compression.CompressionLevel.Optimal,
        };
    else if (args[i] == "--denoise-strength" && i + 1 < args.Length)
        Denoise.Strength = double.Parse(args[++i], CultureInfo.InvariantCulture);
    else if (args[i] == "--probe" && i + 1 < args.Length)
    {
        var parts = args[++i].Split(',');
        probes.Add((int.Parse(parts[0]), int.Parse(parts[1])));
    }
    else inputs.Add(args[i]);
}

if (inputs.Count == 0)
{
    Console.Error.WriteLine("Usage: MerrillProto <file-or-folder>... [-o <output folder>] [--info]");
    return 2;
}

var files = new List<string>();
foreach (string input in inputs)
{
    if (Directory.Exists(input))
        files.AddRange(Directory.EnumerateFiles(input, "*.x3f", SearchOption.AllDirectories).Order());
    else
        files.Add(input);
}

int failures = 0;
foreach (string file in files)
{
    try
    {
        if (dump is not null)
        {
            var m = X3fFile.Load(file).Camf.Matrices[dump];
            Console.WriteLine(m.IsFloat ? Vec(m.Floats) : string.Join(" ", m.Integers));
        }
        else if (infoOnly) PrintInfo(file);
        else Convert(file, outputFolder ?? Path.GetDirectoryName(Path.GetFullPath(file))!, probes, gainMode, compare, denoise, desaturateShadows, saturationMap, desaturateHighlights, simulatedWhiteBalance, shotData, previews);
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"{Path.GetFileName(file)}: FAILED - {ex.GetType().Name}: {ex.Message}");
    }
}
return failures == 0 ? 0 : 1;

static string Vec(IEnumerable<double> v, string format = "0.####") =>
    string.Join(" ", v.Select(x => x.ToString(format, CultureInfo.InvariantCulture)));

// Prints the mean of a 15x15 pixel patch at a position inside the active area:
// raw layer values, black-subtracted and normalised values, the same after
// white balance, and the resulting linear sRGB values.
static void Probe(RawImage image, ColorData color, int col, int row)
{
    int top = color.ActiveArea?[0] ?? 0, left = color.ActiveArea?[1] ?? 0;
    var raw = new double[3];
    const int Half = 7;
    for (int r = -Half; r <= Half; r++)
        for (int c = -Half; c <= Half; c++)
        {
            int i = ((top + row + r) * image.Columns + left + col + c) * 3;
            for (int k = 0; k < 3; k++) raw[k] += image.Data[i + k];
        }
    for (int k = 0; k < 3; k++) raw[k] /= (2 * Half + 1) * (2 * Half + 1);

    var norm = new double[3];
    var balanced = new double[3];
    for (int k = 0; k < 3; k++)
    {
        norm[k] = (raw[k] - color.BlackLevel[k]) / (color.WhiteLevel[k] - color.BlackLevel[k]);
        balanced[k] = norm[k] * color.Gain[k];
    }
    double[] m = Mat3.Mul(Mat3.XyzToSrgb, color.BmtToXyz);
    var rgb = new double[3];
    for (int k = 0; k < 3; k++)
        rgb[k] = color.IsoScaling * (m[3 * k] * balanced[0] + m[3 * k + 1] * balanced[1] + m[3 * k + 2] * balanced[2]);

    Console.WriteLine($"    probe ({col},{row}): raw {Vec(raw, "0.0")} | normalised {Vec(norm)} | " +
                      $"balanced {Vec(balanced)} | linear sRGB {Vec(rgb)}");
}

static void Convert(string file, string outputFolder, List<(int Col, int Row)> probes, string gainMode, bool compare,
                    bool denoise, bool desaturateShadows, bool saturationMap, bool desaturateHighlights, string? simulatedWhiteBalance, bool shotData, bool previews)
{
    var watch = Stopwatch.StartNew();
    var x3f = X3fFile.Load(file);
    long loadMs = watch.ElapsedMilliseconds;

    var image = x3f.DecodeRaw();
    long decodeMs = watch.ElapsedMilliseconds - loadMs;

    var color = Processor.Process(x3f, image);
    DngWriter.SimulatedGain = simulatedWhiteBalance is null ? null
        : Processor.GainFor(x3f.Camf, simulatedWhiteBalance)
          ?? throw new InvalidDataException($"No white balance gains for '{simulatedWhiteBalance}'.");
    // Before the border correction, as in the Kalpanika X3F Tools.
    string? denoised = denoise ? Denoise.Apply(image, color) : null;
    // After the noise reduction, which changes the values of saturated pixels.
    string? saturated = saturationMap ? Saturation.Apply(image, x3f.Camf, color) : null;

    string model = x3f.Properties.GetValueOrDefault("CAMMODEL", "SIGMA (unknown model)");
    string make = x3f.Properties.GetValueOrDefault("CAMMANUF", "SIGMA");

    Directory.CreateDirectory(outputFolder);
    string baseName = Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(file));
    // Border correction: as a DNG gain map (default), stored in the pixel
    // data (--bake-gain) or not at all (--no-gain).
    SpatialGain? gain = gainMode == "none" ? null : SpatialGain.Create(x3f);
    if (gain is not null && Processor.Diagnostics)
        for (int k = 0; k < 3; k++)
        {
            var t = gain.Tables[k];
            Console.WriteLine($"    gain layer {k}: {t.Rows}x{t.Columns}, centre {t.At(0.5, 0.5):0.000}, " +
                              $"corners {t.At(0, 0):0.000} {t.At(0, 1):0.000} {t.At(1, 0):0.000} {t.At(1, 1):0.000}, " +
                              $"min {t.Gain.Min():0.000}, max {t.Gain.Max():0.000}");
        }

    // After the noise reduction, on the values as they are with the border correction.
    string? shadows = desaturateShadows ? ShadowDesaturation.Apply(image, color, gain) : null;
    string? highlights = desaturateHighlights ? HighlightDesaturation.Apply(image, color, gain) : null;

    // With --bake-gain the border correction is in the pixel data and no longer a table.
    string borderCorrection = gain is null ? "none" : $"{gainMode}, {gain.Description}";
    if (gain is not null && gainMode == "bake")
    {
        gain.ApplyTo(image, color.BlackLevel);
        gain = null;
    }

    // Preview images as in Adobe's own DNG files: a small one of at most 256
    // pixels and a JPEG of at least 1024 pixels on the longer side.
    long previewStart = watch.ElapsedMilliseconds;
    RgbImage? thumbnail = null;
    byte[]? previewJpeg = null;
    if (previews)
    {
        thumbnail = Preview.Render(image, color, Preview.ReductionFor(image, color, 256), gain);
        var preview = Preview.Render(image, color, Preview.ReductionFor(image, color, 1024, atLeast: true), gain);
        previewJpeg = BaselineJpeg.Encode(preview, quality: 90);
    }
    long previewMs = watch.ElapsedMilliseconds - previewStart;

    long writeStart = watch.ElapsedMilliseconds;
    DngWriter.Write(baseName + ".dng", image, color, make, model, x3f.Rotation, gain,
        shotData ? x3f.Properties : null, Path.GetFileName(file), thumbnail, previewJpeg);
    long writeMs = watch.ElapsedMilliseconds - writeStart;
    long fileSize = new FileInfo(baseName + ".dng").Length;
    if (x3f.GetJpegPreview() is { } jpeg) File.WriteAllBytes(baseName + ".embedded.jpg", jpeg);

    foreach (var (col, row) in probes) Probe(image, color, col, row);

    // Reduced copy of the camera JPEG, made beforehand by an external tool.
    if (compare && File.Exists(baseName + ".embedded.bmp"))
    {
        double[] shading = x3f.Camf.GetFloatsForWhiteBalance("WhiteBalanceColorShadingFactor", color.WhiteBalance, 4) ?? [0, 0, 0, 0];
        Compare.CsvPath = Path.Combine(outputFolder, "grey-cells.csv");
        Compare.CsvLabel = FormattableString.Invariant(
            $"{Path.GetFileNameWithoutExtension(file)};{model.Replace("SIGMA ", "")};{x3f.Camf.GetFloat("CaptureAperture")};{shading[0]};{shading[1]};{shading[2]};{shading[3]};{color.Gain[0]};{color.Gain[1]};{color.Gain[2]};{color.IsoScaling}");
    }
    if (compare && File.Exists(baseName + ".embedded.bmp"))
        Compare.Run(image, color, gain, baseName + ".embedded.bmp");

    Console.WriteLine(
        $"{Path.GetFileName(file)}: {model}, X3F {x3f.VersionMajor}.{x3f.VersionMinor}, " +
        $"{image.Columns}x{image.Rows}, rotation {x3f.Rotation}, WB '{color.WhiteBalance}', " +
        $"ISO factor {color.IsoScaling:0.##}, colour mode '{x3f.ColorMode}' {(color.ColorMode is null ? "not applied" : "applied")}\n" +
        $"    black {Vec(color.BlackLevel, "0.0")} (dev {Vec(color.BlackDeviation, "0.0")}), " +
        $"white {string.Join(" ", color.WhiteLevel)}, gain {Vec(color.Gain)}\n" +
        $"    bad pixels fixed {color.BadPixelsFixed}, left {color.BadPixelsLeft}, " +
        $"active area {(color.ActiveArea is { } a ? string.Join(" ", a) : "none")}\n" +
        $"    border correction: {borderCorrection}\n" +
        $"    noise reduction: {denoised ?? "none"}\n" +
        $"    saturated pixels: {saturated ?? "not marked"}\n" +
        $"    shadow desaturation: {shadows ?? "none"}\n" +
        $"    highlight desaturation: {highlights ?? "none"}\n" +
        $"    preview images: {(thumbnail is null ? "none" : $"{thumbnail.Width}x{thumbnail.Height} and JPEG of {previewJpeg!.Length / 1000} kB, {previewMs} ms")}\n" +
        $"    DNG: compression {DngWriter.Compression}, {fileSize / 1e6:0.0} MB, written in {writeMs} ms\n" +
        $"    load {loadMs} ms, decode {decodeMs} ms, total {watch.ElapsedMilliseconds} ms");
}

static void PrintInfo(string file)
{
    var x3f = X3fFile.Load(file);
    Console.WriteLine($"=== {file}");
    Console.WriteLine($"X3F {x3f.VersionMajor}.{x3f.VersionMinor}, {x3f.Columns}x{x3f.Rows}, rotation {x3f.Rotation}, " +
                      $"WB '{x3f.WhiteBalance}', colour mode '{x3f.ColorMode}'");
    Console.WriteLine("Sections: " + string.Join(", ", x3f.Sections.Select(s => $"{s.Type}({s.Size})")));

    Console.WriteLine("-- PROP");
    foreach (var (name, value) in x3f.Properties) Console.WriteLine($"  {name} = {value}");

    Console.WriteLine("-- CAMF texts");
    foreach (var (name, value) in x3f.Camf.Texts)
        Console.WriteLine($"  {name} = {(value.Length > 70 ? value[..70] + "..." : value)}");

    Console.WriteLine("-- CAMF property lists");
    foreach (var (name, list) in x3f.Camf.PropertyLists)
        Console.WriteLine($"  {name}: {string.Join(", ", list.Select(p => $"{p.Key}={p.Value}"))}");

    Console.WriteLine("-- CAMF matrices");
    foreach (var (name, m) in x3f.Camf.Matrices)
    {
        string dims = string.Join("x", m.Dimensions);
        string values = m.Count > 56 ? "" :
            " = " + (m.IsFloat ? Vec(m.Floats) : string.Join(" ", m.Integers.Select(v => ((int)v).ToString())));
        Console.WriteLine($"  {name} [{(m.IsFloat ? "float" : "int")} {dims}]{values}");
    }
}
