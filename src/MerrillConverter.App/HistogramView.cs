using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using MerrillConverter.Core.Histogram;

namespace MerrillConverter.App;

/// <summary>
/// Draws the histogram of a file (SRS-UI-027): the brightness as a filled
/// area, red, green and blue as lines, and a line that marks the camera
/// white. Every stop has the same width; the heights are proportional to the
/// number of pixels, and the highest class fills the height.
/// </summary>
public sealed class HistogramView : FrameworkElement
{
    /// <summary>The histogram to draw; nothing is drawn without one.</summary>
    public static readonly DependencyProperty HistogramProperty = DependencyProperty.Register(
        nameof(Histogram), typeof(RawHistogram), typeof(HistogramView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// The colour of texts beside the diagram. The area and the line of the
    /// camera white take it; it also tells whether the background is light
    /// or dark.
    /// </summary>
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(HistogramView),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double CurveThickness = 1.25;

    private static readonly Pen[] PensOnLight =
        [CreatePen(0xC4, 0x2B, 0x1C), CreatePen(0x10, 0x7C, 0x10), CreatePen(0x00, 0x5F, 0xB8)];

    private static readonly Pen[] PensOnDark =
        [CreatePen(0xFF, 0x6B, 0x5E), CreatePen(0x5F, 0xCF, 0x5F), CreatePen(0x5A, 0xB0, 0xFF)];

    public RawHistogram? Histogram
    {
        get => (RawHistogram?)GetValue(HistogramProperty);
        set => SetValue(HistogramProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>
    /// The points of a curve in a diagram of the given size: one per class,
    /// in the middle of the class.
    /// </summary>
    /// <param name="counts">The number of pixels per class.</param>
    /// <param name="highest">The number of pixels that fills the height of the diagram.</param>
    /// <param name="size">The size of the diagram; the origin is its upper left corner.</param>
    public static Point[] CurvePoints(IReadOnlyList<long> counts, long highest, Size size)
    {
        ArgumentNullException.ThrowIfNull(counts);
        return [.. counts.Select((count, i) => new Point(
            (i + 0.5) * size.Width / counts.Count,
            highest > 0 ? size.Height * (1 - (double)count / highest) : size.Height))];
    }

    /// <summary>Lets a screen reader find the histogram, with the name and the description that the window gives it.</summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        if (Histogram is not { } histogram || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var size = new Size(ActualWidth, ActualHeight);
        IReadOnlyList<long>[] colors = [histogram.Red, histogram.Green, histogram.Blue];
        long highest = Math.Max(histogram.Brightness.Max(), colors.Max(curve => curve.Max()));

        Point[] brightness = CurvePoints(histogram.Brightness, highest, size);
        Point[] outline = [new(brightness[0].X, size.Height), .. brightness, new(brightness[^1].X, size.Height)];
        drawingContext.PushOpacity(0.3);
        drawingContext.DrawGeometry(Foreground, null, CreateGeometry(outline, isFilled: true));
        drawingContext.Pop();

        // The camera white lies between two classes; the line is one pixel wide.
        double white = size.Width * RawHistogram.StopsBelowWhite / (RawHistogram.StopsBelowWhite + RawHistogram.StopsAboveWhite);
        drawingContext.PushOpacity(0.6);
        drawingContext.DrawRectangle(Foreground, null, new Rect(Math.Round(white), 0, 1, size.Height));
        drawingContext.Pop();

        Pen[] pens = IsLight(Foreground) ? PensOnDark : PensOnLight;
        for (int i = 0; i < colors.Length; i++)
        {
            drawingContext.DrawGeometry(null, pens[i], CreateGeometry(CurvePoints(colors[i], highest, size), isFilled: false));
        }
    }

    private static StreamGeometry CreateGeometry(Point[] points, bool isFilled)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(points[0], isFilled, isClosed: isFilled);
            context.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        return geometry;
    }

    /// <summary>Whether a text colour is light, as on a dark background.</summary>
    private static bool IsLight(Brush brush) =>
        brush is SolidColorBrush { Color: var color } && 0.299 * color.R + 0.587 * color.G + 0.114 * color.B > 128;

    private static Pen CreatePen(byte red, byte green, byte blue)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(red, green, blue)), CurveThickness);
        pen.Freeze();
        return pen;
    }

    private sealed class Peer(HistogramView owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(HistogramView);
    }
}
