using MerrillConverter.Core.Conversion;
using Xunit;

namespace MerrillConverter.Core.Tests.Conversion;

/// <summary>
/// Bringing a file to the disk in parts, so that a cancel does not wait for
/// the whole file (WP-18.6; SRS-JOB-017, TC-U-118).
/// </summary>
public class PartwiseFlushedStreamTests
{
    private const int PartLength = 100;
    private static readonly byte[] Content = [.. Enumerable.Range(0, 1050).Select(i => (byte)(i * 7))];

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    // TC-U-118: whatever the lengths of the single writes are, the content
    // arrives unchanged and is flushed after every full part.
    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(100)]
    [InlineData(250)]
    [InlineData(1050)]
    public void TC_U_118_ContentArrivesUnchanged_AndIsFlushedAfterEveryPart(int writeLength)
    {
        using var inner = new MemoryStream();
        var flushedAt = new List<long>();
        using var stream = new PartwiseFlushedStream(inner, () => flushedAt.Add(inner.Length), PartLength, TestToken);

        for (int offset = 0; offset < Content.Length; offset += writeLength)
            stream.Write(Content, offset, Math.Min(writeLength, Content.Length - offset));

        Assert.Equal(Content, inner.ToArray());
        Assert.Equal(Enumerable.Range(1, 10).Select(part => (long)part * PartLength), flushedAt);
    }

    // TC-U-118: a cancel during a flush ends a single long write before the
    // next part, although the writer does not check the signal itself.
    [Fact]
    public void TC_U_118_CancelDuringAFlush_EndsTheWriteBeforeTheNextPart()
    {
        using var inner = new MemoryStream();
        using var cancellation = new CancellationTokenSource();
        int flushes = 0;
        using var stream = new PartwiseFlushedStream(inner, () =>
        {
            if (++flushes == 3) cancellation.Cancel();
        }, PartLength, cancellation.Token);

        Assert.Throws<OperationCanceledException>(() => stream.Write(Content));

        Assert.Equal(3, flushes);
        Assert.Equal(3 * PartLength, inner.Length);
    }
}
