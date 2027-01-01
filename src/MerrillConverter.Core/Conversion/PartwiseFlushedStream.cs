namespace MerrillConverter.Core.Conversion;

/// <summary>
/// Passes what is written on to a file and has it brought to the disk in
/// parts, with a check of the cancellation signal before each part.
/// </summary>
/// <remarks>
/// Windows cannot interrupt the flush of a file to the disk. One flush of a
/// whole DNG file at its end would hold up a cancel for several seconds on a
/// slow disk; in parts, a cancel waits for one part at most.
/// </remarks>
/// <param name="inner">The stream of the file; it stays open.</param>
/// <param name="flushToDisk">Brings everything written so far to the disk.</param>
/// <param name="partLength">The number of bytes after which the file is flushed.</param>
/// <param name="cancellationToken">Checked before each part.</param>
public sealed class PartwiseFlushedStream(
    Stream inner, Action flushToDisk, int partLength, CancellationToken cancellationToken) : Stream
{
    // The bytes written since the last flush to the disk.
    private int _unflushed;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    /// <exception cref="OperationCanceledException">The write was cancelled.</exception>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        while (!buffer.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int count = Math.Min(buffer.Length, partLength - _unflushed);
            inner.Write(buffer[..count]);
            buffer = buffer[count..];
            _unflushed += count;
            if (_unflushed == partLength)
            {
                cancellationToken.ThrowIfCancellationRequested();
                flushToDisk();
                _unflushed = 0;
            }
        }
    }

    public override void Flush() => inner.Flush();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
