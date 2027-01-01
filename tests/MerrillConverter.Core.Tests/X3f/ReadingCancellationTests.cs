using System.Buffers.Binary;
using MerrillConverter.Core.Tests.Synthetic;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.X3f;

/// <summary>The reading of an X3F file stops on cancel (WP-2.1; section 6.2 of the architecture documentation, SRS-JOB-017).</summary>
public class ReadingCancellationTests
{
    [Fact]
    public void Read_WithCancelledSignal_EndsWithOperationCanceledException()
    {
        var file = new SyntheticX3f().Build();
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => X3fReader.Read(new MemoryStream(file), source.Token));
    }

    [Fact]
    public void Read_CancelledWhileTheRawImageIsRead_EndsWithOperationCanceledException()
    {
        var synthetic = new SyntheticX3f { Width = 200, Height = 120 };
        byte[] file = synthetic.Build();
        var (offset, size) = LastSection(file);
        using var source = new CancellationTokenSource();
        // The signal is given when the last byte of the raw image has been read, before it is decoded.
        using var stream = new CancellingStream(file, offset + size - 1, source);

        Assert.ThrowsAny<OperationCanceledException>(() => X3fReader.Read(stream, source.Token));
        Assert.True(stream.Triggered);
    }

    [Fact]
    public void Read_WithSignalNotGiven_ReadsTheImage()
    {
        var synthetic = new SyntheticX3f { Width = 20, Height = 12 };
        using var source = new CancellationTokenSource();

        var image = X3fReader.Read(new MemoryStream(synthetic.Build()), source.Token).RawImage;

        Assert.Equal(synthetic.LayerValues(), image.Data);
    }

    /// <summary>Offset and size of the last section of a synthetic file, which is the raw image.</summary>
    private static (long Offset, long Size) LastSection(byte[] file)
    {
        int directory = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(file.Length - 4));
        int count = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(directory + 8));
        int lastEntry = directory + 12 + 12 * (count - 1);
        return (BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(lastEntry)),
                BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(lastEntry + 4)));
    }

    /// <summary>A stream over bytes that gives the cancellation signal when the byte at a position is read.</summary>
    private sealed class CancellingStream(byte[] data, long trigger, CancellationTokenSource source) : MemoryStream(data, writable: false)
    {
        public bool Triggered { get; private set; }

        public override int Read(Span<byte> buffer)
        {
            long start = Position;
            int read = base.Read(buffer);
            Check(start, read);
            return read;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            long start = Position;
            int read = base.Read(buffer, offset, count);
            Check(start, read);
            return read;
        }

        private void Check(long start, int read)
        {
            if (start <= trigger && trigger < start + read)
            {
                Triggered = true;
                source.Cancel();
            }
        }
    }
}
