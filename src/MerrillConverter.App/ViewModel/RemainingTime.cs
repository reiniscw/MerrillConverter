using MerrillConverter.App.Resources;

namespace MerrillConverter.App.ViewModel;

/// <summary>
/// The estimate how long a run will still take (SRS-UI-051): the time since
/// its start, extended to the work that is left. Skipped files take no time
/// and are left out; before the first conversion has ended there is no
/// estimate, because the steps of a conversion differ much in length.
/// </summary>
/// <param name="clock">The clock; a test passes a stand-in.</param>
/// <param name="fileCount">The number of files of the run.</param>
public sealed class RemainingTime(TimeProvider clock, int fileCount)
{
    private static readonly TimeSpan ShortestInterval = TimeSpan.FromSeconds(1);

    private long _start;
    private long _lastEstimate;
    private bool[] _isSkipped = new bool[fileCount];
    private int _skippedEnded;
    private bool _hasConversionEnded;

    /// <summary>The text of the last estimate; empty as long as there is none.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>The conversions begin.</summary>
    /// <param name="isSkipped">For each file of the run whether it will be skipped.</param>
    public void Start(bool[] isSkipped)
    {
        _isSkipped = isSkipped;
        _start = clock.GetTimestamp();
    }

    /// <summary>A file has its result.</summary>
    public void Complete(int index)
    {
        if (_isSkipped[index])
        {
            _skippedEnded++;
        }
        else
        {
            _hasConversionEnded = true;
        }
    }

    /// <summary>Estimates anew, at most once per second, so that the text can be read.</summary>
    /// <param name="progress">The progress of the run, from 0 to 1 (SRS-JOB-022).</param>
    public void Update(double progress)
    {
        if (!_hasConversionEnded || (Text.Length > 0 && clock.GetElapsedTime(_lastEstimate) < ShortestInterval))
        {
            return;
        }

        int conversions = fileCount - _isSkipped.Count(skipped => skipped);
        double done = (progress * fileCount - _skippedEnded) / conversions;
        if (done is > 0 and < 1)
        {
            _lastEstimate = clock.GetTimestamp();
            Text = Format(clock.GetElapsedTime(_start) * ((1 - done) / done));
        }
    }

    /// <summary>In steps of 5 seconds below a minute, then in minutes, from an hour on in hours and minutes.</summary>
    public static string Format(TimeSpan time)
    {
        var culture = Texts.CultureOf(Texts.Language);
        int seconds = Math.Max(5, (int)Math.Ceiling(time.TotalSeconds / 5) * 5);
        int minutes = (int)Math.Round(time.TotalMinutes, MidpointRounding.AwayFromZero);
        return seconds < 60 ? string.Format(culture, Texts.Get("Format_RemainingSeconds"), seconds)
            : minutes <= 1 ? Texts.Get("Remaining_OneMinute")
            : minutes < 60 ? string.Format(culture, Texts.Get("Format_RemainingMinutes"), minutes)
            : string.Format(culture, Texts.Get("Format_RemainingHours"), minutes / 60, minutes % 60);
    }
}
