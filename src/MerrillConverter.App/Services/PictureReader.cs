using System.Windows.Media.Imaging;
using MerrillConverter.Core.Histogram;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.App.Services;

/// <summary>Reads preview and histogram with the conversion library and the JPEG decoder of Windows.</summary>
public sealed class PictureReader : IPictureReader
{
    /// <inheritdoc/>
    public BitmapSource? ReadPreview(string path, CancellationToken cancellationToken) =>
        ReadCameraImage(path, PreviewDecoder.MaxWidth, cancellationToken);

    /// <inheritdoc/>
    public BitmapSource? ReadLargePreview(string path, CancellationToken cancellationToken) =>
        ReadCameraImage(path, int.MaxValue, cancellationToken);

    /// <inheritdoc/>
    public RawHistogram? ComputeHistogram(string path, CancellationToken cancellationToken) =>
        NullOnFailure(() => HistogramCalculator.Compute(path, cancellationToken));

    private static BitmapSource? ReadCameraImage(string path, int maxWidth, CancellationToken cancellationToken) => NullOnFailure(() =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (X3fReader.ReadCameraImage(path) is not { } cameraImage)
        {
            return null;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return PreviewDecoder.Decode(cameraImage, maxWidth);
    });

    /// <summary>
    /// Whatever the reason of a failure - not an X3F file, no access, a
    /// damaged JPEG image - the main window says that there is no preview or
    /// no histogram (SRS-UI-031); the shot data are not affected.
    /// </summary>
    private static T? NullOnFailure<T>(Func<T?> read)
        where T : class
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}
