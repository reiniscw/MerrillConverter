using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace MerrillConverter.Core.Jpeg;

/// <summary>
/// Output of one JPEG data stream: marker segments byte by byte, the
/// entropy-coded data bit by bit with a stuffed zero byte after every 0xFF
/// byte (ITU-T T.81, B.1.1.5 and F.1.2.3).
/// </summary>
internal sealed class JpegStreamWriter
{
    private byte[] buffer;
    private int position;

    // Bits not yet written; the newest in the lowest positions.
    private ulong pending;
    private int pendingCount;

    public JpegStreamWriter(int capacity)
    {
        buffer = new byte[Math.Max(capacity, 1024)];
    }

    /// <summary>
    /// Makes room for <paramref name="bytes"/> more bytes. <see cref="WriteBits"/>
    /// does not check the room; its caller reserves it beforehand: two bytes
    /// for every eight bits because of the stuffed bytes, and eight bytes for
    /// the bits still pending.
    /// </summary>
    public void EnsureCapacity(int bytes)
    {
        if (buffer.Length - position < bytes)
            Array.Resize(ref buffer, Math.Max(buffer.Length * 2, position + bytes));
    }

    public void WriteMarker(byte marker)
    {
        EnsureCapacity(2);
        buffer[position++] = 0xFF;
        buffer[position++] = marker;
    }

    /// <summary>Writes a marker followed by the length field of its segment.</summary>
    public void WriteSegmentStart(byte marker, int payloadLength)
    {
        WriteMarker(marker);
        WriteUInt16(payloadLength + 2);
    }

    public void WriteByte(int value)
    {
        EnsureCapacity(1);
        buffer[position++] = (byte)value;
    }

    public void WriteUInt16(int value)
    {
        EnsureCapacity(2);
        buffer[position++] = (byte)(value >> 8);
        buffer[position++] = (byte)value;
    }

    public void WriteBytes(ReadOnlySpan<byte> values)
    {
        EnsureCapacity(values.Length);
        values.CopyTo(buffer.AsSpan(position));
        position += values.Length;
    }

    /// <summary>
    /// Appends the lowest <paramref name="length"/> bits (at most 32) of
    /// <paramref name="value"/> to the entropy-coded data; <paramref name="value"/>
    /// has no bit set above them.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteBits(uint value, int length)
    {
        // Fewer than 32 bits are pending between calls; they are written 32 at a time.
        ulong bits = (pending << length) | value;
        int count = pendingCount + length;
        if (count >= 32)
        {
            count -= 32;
            uint word = (uint)(bits >> count);
            if (((~word - 0x01010101u) & word & 0x80808080u) == 0)
            {
                // No byte of the word is 0xFF.
                BinaryPrimitives.WriteUInt32BigEndian(buffer.AsSpan(position), word);
                position += 4;
            }
            else
            {
                WriteStuffed(word, 4);
            }
        }
        pending = bits;
        pendingCount = count;
    }

    /// <summary>Writes the pending bits, the last byte filled with 1-bits.</summary>
    public void FlushBits()
    {
        EnsureCapacity(8);
        int fill = (8 - pendingCount % 8) % 8;
        int count = pendingCount + fill;
        WriteStuffed((uint)(pending << fill) | ((1u << fill) - 1), count / 8);
        pending = 0;
        pendingCount = 0;
    }

    // Writes the lowest byteCount bytes of word, the highest first, each 0xFF followed by a stuffed 0.
    private void WriteStuffed(uint word, int byteCount)
    {
        for (int shift = 8 * (byteCount - 1); shift >= 0; shift -= 8)
        {
            byte b = (byte)(word >> shift);
            buffer[position++] = b;
            if (b == 0xFF)
                buffer[position++] = 0;
        }
    }

    public byte[] ToArray() => buffer.AsSpan(0, position).ToArray();
}
