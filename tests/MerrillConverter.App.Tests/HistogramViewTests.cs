using System.Windows;
using Xunit;

namespace MerrillConverter.App.Tests;

/// <summary>The curves of the histogram (SRS-UI-027).</summary>
public class HistogramViewTests
{
    [Fact]
    public void CurvePoints_AreProportionalToTheCountsAndStandInTheMiddleOfTheClasses()
    {
        Point[] points = HistogramView.CurvePoints([0, 50, 200, 100], 200, new Size(80, 40));

        Assert.Equal([new Point(10, 40), new Point(30, 30), new Point(50, 0), new Point(70, 20)], points);
    }

    [Fact]
    public void CurvePoints_WithoutAnyPixel_LieOnTheGround()
    {
        Assert.Equal([new Point(20, 40), new Point(60, 40)], HistogramView.CurvePoints([0, 0], 0, new Size(80, 40)));
    }
}
