// Converter for the command line (WP-2.12) and measuring program (WP-4.3,
// WP-5.6; section 4 of the test concept): converts X3F files with the
// conversion library and records, for every file, the result, the cause, the
// notes, the time of every step taken from the progress reports and the
// largest memory demand of the process.
//
// Usage: MerrillConverter.CommandLineConverter -o <output folder> [options] <file or folder>...
//
//   -o, --output <folder>                    Folder of the DNG files (required).
//   --color-noise-reduction on|off           Default on.
//   --dark-tone-desaturation on|off          Default on.
//   --highlight-desaturation on|off          Default off.
//   --additional-border-correction on|off    Default on.
//   --color-mode-matrix on|off               Default off.
//   --luminance-noise-reduction on|off       Default on; acts only with the colour noise reduction.
//   --blue-tone-adjustment on|off            Default on.
//   --csv <file>                             Also write the table of the measurements as CSV.
//   --run <n>                                Convert all files in one run of the library
//                                            (RunPlan, ConversionRun) with n conversions at
//                                            the same time (TC-A-04), instead of one at a time.
//
// One at a time (default): a folder is searched with its subdirectories for X3F
// files; their DNG files keep the relative path below the output folder. The
// time of a step runs from the progress report of the step before it. The
// memory values are the peak working set and the peak private bytes (peak
// commit) of this process since its start, read after each file: for the
// demand of a single conversion, convert one file per start of the program.
//
// Run (--run n): the files and folders are planned as the application plans
// them (folders with subdirectories, target directory = output folder, rule
// "overwrite"). For each file the time from the start of its conversion to its
// result and the times of its steps are recorded; the table ends with the time
// of the whole run and the peak memory of the process.
//
// Exit code: 0 when every file is converted, 1 when a file is not, 2 for wrong
// arguments.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using MerrillConverter.Core;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

string? outputFolder = null, csvPath = null;
int? runConversions = null;
var options = new ConversionOptions();
var inputs = new List<string>();
try
{
    for (int i = 0; i < args.Length; i++)
    {
        string Value() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");
        bool Switch() => Value() switch
        {
            "on" => true,
            "off" => false,
            var other => throw new ArgumentException($"{args[i - 1]} takes on or off, not '{other}'."),
        };

        switch (args[i])
        {
            case "-o" or "--output": outputFolder = Value(); break;
            case "--csv": csvPath = Value(); break;
            case "--run":
                runConversions = int.TryParse(Value(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1
                    ? n : throw new ArgumentException("--run takes a number of at least 1.");
                break;
            case "--color-noise-reduction": options = options with { ColorNoiseReduction = Switch() }; break;
            case "--dark-tone-desaturation": options = options with { DarkToneDesaturation = Switch() }; break;
            case "--highlight-desaturation": options = options with { HighlightDesaturation = Switch() }; break;
            case "--additional-border-correction": options = options with { AdditionalBorderCorrection = Switch() }; break;
            case "--luminance-noise-reduction": options = options with { LuminanceNoiseReduction = Switch() }; break;
            case "--blue-tone-adjustment": options = options with { BlueToneAdjustment = Switch() }; break;
            case "--color-mode-matrix": options = options with { ColorModeMatrix = Switch() }; break;
            case var option when option.StartsWith('-'): throw new ArgumentException($"Unknown option {option}.");
            default: inputs.Add(args[i]); break;
        }
    }
    if (outputFolder is null || inputs.Count == 0)
        throw new ArgumentException("An output folder and at least one file or folder are needed.");
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    Console.Error.WriteLine("Usage: MerrillConverter.CommandLineConverter -o <output folder> [--color-noise-reduction on|off] " +
        "[--dark-tone-desaturation on|off] [--highlight-desaturation on|off] [--additional-border-correction on|off] " +
        "[--color-mode-matrix on|off] [--luminance-noise-reduction on|off] [--blue-tone-adjustment on|off] [--csv <file>] [--run <n>] <file or folder>...");
    return 2;
}

Measurement.PrintEnvironment(options);
var converter = new TimedConverter(new FileConverter());
List<Measurement> rows;
if (runConversions is { } parallel)
{
    rows = await Measurement.ExecuteRunAsync(converter, inputs, outputFolder, options, parallel);
}
else
{
    rows = [];
    foreach (var (source, target) in Measurement.OneAtATimeFiles(inputs, outputFolder))
        rows.Add(Measurement.ConvertOne(converter, source, target, options));
}

Measurement.PrintTable(rows);
if (csvPath is not null)
{
    Measurement.WriteCsv(csvPath, rows);
    Console.WriteLine($"CSV written to {csvPath}");
}
int notConverted = rows.Count(row => row.Result is { } result && result.Status != ResultStatus.Converted);
int files = rows.Count(row => row.Result is not null);
Console.WriteLine($"{files - notConverted} of {files} files converted.");
return notConverted == 0 ? 0 : 1;

/// <summary>
/// The conversion of one file with the time of every step from its progress
/// reports, for one conversion at a time and for the conversions of a run.
/// </summary>
internal sealed class TimedConverter(IFileConverter converter) : IFileConverter
{
    /// <summary>The times of the files converted so far, by source path; filled from several threads in a run.</summary>
    public ConcurrentDictionary<string, FileTimes> Times { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A stopwatch started with the run (or the program), for the start of each conversion.</summary>
    public Stopwatch Clock { get; } = Stopwatch.StartNew();

    public ConversionResult Convert(string sourcePath, TargetFile target, ConversionOptions options,
        Action<ConversionProgress>? progress, CancellationToken cancellationToken)
    {
        var steps = new TimeSpan[StepContext.StepCount];
        TimeSpan start = Clock.Elapsed;
        var watch = Stopwatch.StartNew();
        TimeSpan last = TimeSpan.Zero;
        ConversionResult result = converter.Convert(sourcePath, target, options, report =>
        {
            TimeSpan now = watch.Elapsed;
            steps[(int)report.CompletedStep] += now - last;
            last = now;
            progress?.Invoke(report);
        }, cancellationToken);
        Times[sourcePath] = new FileTimes(start, watch.Elapsed, steps);
        return result;
    }
}

/// <summary>When a conversion started (from the start of the clock), how long it took, and the time of each step.</summary>
internal sealed record FileTimes(TimeSpan Start, TimeSpan Total, TimeSpan[] Steps);

/// <summary>One row of the table: a file, or the whole run (<see cref="Result"/> null).</summary>
internal sealed record Measurement(string Name, ConversionResult? Result, FileTimes? Times, long PeakWorkingSet, long PeakPrivateBytes)
{
    private const double MiB = 1024 * 1024;

    /// <summary>The DNG path of every source file for one conversion at a time: below the output folder, keeping the relative path of a folder's files.</summary>
    public static List<(string Source, string Target)> OneAtATimeFiles(List<string> inputs, string outputFolder)
    {
        var files = new List<(string Source, string Target)>();
        foreach (string input in inputs)
        {
            if (Directory.Exists(input))
            {
                var search = new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive };
                foreach (string source in Directory.EnumerateFiles(input, "*.x3f", search).Order(StringComparer.OrdinalIgnoreCase))
                    files.Add((source, Path.Combine(outputFolder, Path.ChangeExtension(Path.GetRelativePath(input, source), ".dng"))));
            }
            else
            {
                files.Add((input, Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(input) + ".dng")));
            }
        }
        return files;
    }

    /// <summary>Converts one file and prints its result, its step times and the peak memory of the process.</summary>
    public static Measurement ConvertOne(TimedConverter converter, string source, string target, ConversionOptions options)
    {
        ConversionResult result = converter.Convert(source, new TargetFile(target), options, null, CancellationToken.None);
        var (workingSet, privateBytes) = PeakMemory();
        var row = new Measurement(source, result, converter.Times[source], workingSet, privateBytes);
        row.PrintFile(target);
        return row;
    }

    /// <summary>Executes one run of the library with all files and prints the result of each file as it ends.</summary>
    public static async Task<List<Measurement>> ExecuteRunAsync(TimedConverter converter, List<string> inputs, string outputFolder,
        ConversionOptions options, int parallelConversions)
    {
        var fileList = new FileList();
        foreach (string input in inputs)
        {
            if (Directory.Exists(input)) fileList.AddDirectory(input, includeSubdirectories: true);
            else fileList.AddFiles([input]);
        }
        RunPlan plan = RunPlan.Create(fileList.Entries, outputFolder, ExistingTargetFileRule.Overwrite);
        Console.WriteLine($"Run: {plan.Files.Count} files, {parallelConversions} conversions at the same time.");

        var run = new ConversionRun(converter);
        var watch = Stopwatch.StartNew();
        converter.Clock.Restart();
        IReadOnlyList<ConversionResult> results = await run.ExecuteAsync(plan, options, parallelConversions);
        TimeSpan total = watch.Elapsed;
        var (workingSet, privateBytes) = PeakMemory();

        var rows = new List<Measurement>();
        for (int i = 0; i < plan.Files.Count; i++)
        {
            PlannedFile file = plan.Files[i];
            var row = new Measurement(file.SourcePath, results[i], converter.Times.GetValueOrDefault(file.SourcePath), 0, 0);
            row.PrintFile(file.TargetPath);
            rows.Add(row);
        }
        rows.Add(new Measurement("run", null, new FileTimes(TimeSpan.Zero, total, new TimeSpan[StepContext.StepCount]),
            workingSet, privateBytes));
        Console.WriteLine($"run: {total.TotalMilliseconds:0} ms, peak working set {workingSet / MiB:0} MiB, " +
                          $"peak private bytes {privateBytes / MiB:0} MiB");
        return rows;
    }

    /// <summary>The peak working set and the peak private bytes (peak commit charge) of this process since its start.</summary>
    private static (long WorkingSet, long PrivateBytes) PeakMemory()
    {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        return (process.PeakWorkingSet64, process.PeakPagedMemorySize64);
    }

    /// <summary>Prints the computer, the build and the options, for the test report (TC-A-04, TC-A-05).</summary>
    public static void PrintEnvironment(ConversionOptions options)
    {
#if DEBUG
        const string build = "Debug";
#else
        const string build = "Release";
#endif
        using var process = Process.GetCurrentProcess();
        string processor = OperatingSystem.IsWindows()
            ? Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                "ProcessorNameString", null) as string ?? "unknown"
            : "unknown";
        Console.WriteLine($"Merrill Converter {MerrillConverter.Core.Dng.DngWriter.ApplicationVersion} ({build} build), options: {options}");
        Console.WriteLine($"Computer: {processor.Trim()}, {Environment.ProcessorCount} logical processors, " +
                          $"{GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / MiB / 1024:0.0} GiB memory, " +
                          $"{Environment.OSVersion}, .NET {Environment.Version}");
        Console.WriteLine($"Process at start: working set {process.WorkingSet64 / MiB:0} MiB, " +
                          $"private bytes {process.PrivateMemorySize64 / MiB:0} MiB");
    }

    private void PrintFile(string target)
    {
        ConversionResult result = Result!;
        Console.WriteLine(result.Status == ResultStatus.Failed
            ? $"{Name}: {result.Status}, cause {result.Cause}" + (result.CauseMessage is { } message ? $" ({message})" : "")
            : $"{Name}: {result.Status} -> {target}");
        if (result.Notes.Count > 0) Console.WriteLine($"    notes: {string.Join(", ", result.Notes)}");
        if (Times is null) return;
        for (int step = 0; step < Times.Steps.Length; step++)
            Console.WriteLine($"    {(ConversionStep)step,-24}{Times.Steps[step].TotalMilliseconds,10:0.0} ms");
        Console.WriteLine($"    {"total",-24}{Times.Total.TotalMilliseconds,10:0.0} ms");
        if (PeakWorkingSet > 0)
            Console.WriteLine($"    peak working set {PeakWorkingSet / MiB:0} MiB, peak private bytes {PeakPrivateBytes / MiB:0} MiB (process)");
    }

    private static readonly string[] Columns =
    [
        "file", "result", "start ms", .. Enum.GetNames<ConversionStep>().Select(step => step + " ms"), "total ms",
        "peak working set MiB", "peak private bytes MiB",
    ];

    private string[] Cells() =>
    [
        Name,
        Result?.Status.ToString() ?? "",
        Times is null ? "" : Times.Start.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture),
        .. (Times?.Steps ?? new TimeSpan[StepContext.StepCount]).Select(time =>
            Result is null ? "" : time.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture)),
        Times is null ? "" : Times.Total.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture),
        PeakWorkingSet > 0 ? (PeakWorkingSet / MiB).ToString("0", CultureInfo.InvariantCulture) : "",
        PeakPrivateBytes > 0 ? (PeakPrivateBytes / MiB).ToString("0", CultureInfo.InvariantCulture) : "",
    ];

    /// <summary>Prints the measurements as a table: one row per file (file name only), the run last.</summary>
    public static void PrintTable(List<Measurement> rows)
    {
        string[] header = [.. Columns.Select((column, i) => i == 0 ? column : Abbreviate(column))];
        var lines = new List<string[]> { header };
        foreach (Measurement row in rows)
        {
            string[] cells = row.Cells();
            cells[0] = Path.GetFileName(cells[0]);
            lines.Add(cells);
        }
        int[] widths = [.. Enumerable.Range(0, header.Length).Select(i => lines.Max(line => line[i].Length))];
        Console.WriteLine();
        foreach (string[] line in lines)
            Console.WriteLine(string.Join("  ", line.Select((cell, i) => i < 2 ? cell.PadRight(widths[i]) : cell.PadLeft(widths[i]))));
    }

    /// <summary>The column name without " ms"/" MiB" and in short form, for the table on the console.</summary>
    private static string Abbreviate(string column) => column switch
    {
        "peak working set MiB" => "peakWS MiB",
        "peak private bytes MiB" => "peakPriv MiB",
        _ => column.Replace(" ms", "").Replace("BlackAndWhiteLevel", "Levels").Replace("BorderCorrectionTables", "BorderTables")
            .Replace("DarkToneDesaturation", "DarkTones").Replace("HighlightDesaturation", "Highlights")
            .Replace("ColorNoiseReduction", "NoiseRed"),
    };

    /// <summary>Writes the measurements as CSV (comma, full paths, times in milliseconds, memory in MiB).</summary>
    public static void WriteCsv(string path, List<Measurement> rows)
    {
        static string Quote(string cell) => cell.IndexOfAny([',', '"']) < 0 ? cell : "\"" + cell.Replace("\"", "\"\"") + "\"";
        var text = new StringBuilder();
        text.AppendLine(string.Join(",", Columns.Select(Quote)));
        foreach (Measurement row in rows) text.AppendLine(string.Join(",", row.Cells().Select(Quote)));
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { } folder) Directory.CreateDirectory(folder);
        File.WriteAllText(path, text.ToString());
    }
}
