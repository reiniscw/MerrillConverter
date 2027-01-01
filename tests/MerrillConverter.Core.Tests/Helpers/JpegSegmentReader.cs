namespace MerrillConverter.Core.Tests.Helpers;

/// <summary>
/// One marker segment of a JPEG stream. For a scan header (SOS) the
/// entropy-coded data that follows it is given by its position in the stream.
/// </summary>
internal sealed record JpegSegment(byte Marker, byte[] Payload, int DataStart, int DataLength);

/// <summary>
/// Test helper: splits a JPEG stream into its marker segments (ITU-T T.81,
/// B.1.1). The stream must begin with SOI and end with EOI, with nothing
/// after it.
/// </summary>
internal static class JpegSegmentReader
{
    public const byte Soi = 0xD8, Eoi = 0xD9, Sos = 0xDA, Dht = 0xC4, Dqt = 0xDB, App0 = 0xE0;

    public static IReadOnlyList<JpegSegment> Read(byte[] stream)
    {
        if (stream.Length < 4 || stream[0] != 0xFF || stream[1] != Soi)
            throw new InvalidDataException("The stream does not begin with SOI.");

        var segments = new List<JpegSegment> { new(Soi, [], 0, 0) };
        int position = 2;
        while (true)
        {
            if (position + 2 > stream.Length)
                throw new InvalidDataException("The stream ends without EOI.");
            if (stream[position] != 0xFF)
                throw new InvalidDataException($"No marker at offset {position}.");
            byte marker = stream[position + 1];
            position += 2;

            if (marker == Eoi)
            {
                segments.Add(new JpegSegment(Eoi, [], 0, 0));
                if (position != stream.Length)
                    throw new InvalidDataException("Data after EOI.");
                return segments;
            }
            if (marker is 0x00 or 0xFF or 0x01 or (>= 0xD0 and <= 0xD7) or Soi)
                throw new InvalidDataException($"Unexpected marker 0x{marker:X2} at offset {position - 2}.");

            if (position + 2 > stream.Length)
                throw new InvalidDataException("Segment length is missing.");
            int length = (stream[position] << 8) | stream[position + 1];
            if (length < 2 || position + length > stream.Length)
                throw new InvalidDataException($"Invalid length of segment 0x{marker:X2}.");
            byte[] payload = stream.AsSpan(position + 2, length - 2).ToArray();
            position += length;

            if (marker != Sos)
            {
                segments.Add(new JpegSegment(marker, payload, 0, 0));
                continue;
            }

            // Entropy-coded data: up to the next 0xFF that is not followed by a stuffed 0.
            int start = position;
            while (position + 1 < stream.Length && !(stream[position] == 0xFF && stream[position + 1] != 0x00))
                position += stream[position] == 0xFF ? 2 : 1;
            if (position + 1 >= stream.Length)
                throw new InvalidDataException("The entropy-coded data are not ended by a marker.");
            segments.Add(new JpegSegment(Sos, payload, start, position - start));
        }
    }
}
