using Xunit;

namespace MerrillConverter.Core.Tests.Preview;

/// <summary>Compares two preview images.</summary>
internal static class PreviewComparison
{
    /// <summary>
    /// The same size and no value more than 1 of 255 away (TC-F-02): the
    /// values of a DNG are stored as rationals with 4 to 6 decimals, which can
    /// move a pixel by 1.
    /// </summary>
    public static void AssertClose(string what, byte[] expected, byte[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        int largest = 0, differing = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            int difference = Math.Abs(expected[i] - actual[i]);
            largest = Math.Max(largest, difference);
            if (difference != 0) differing++;
        }
        TestContext.Current.SendDiagnosticMessage($"{what}: {differing} of {expected.Length} values of the small preview image differ, by at most {largest}.");
        Assert.True(largest <= 1, $"{what}: a value of the small preview image differs by {largest}; {differing} values differ.");
    }
}
