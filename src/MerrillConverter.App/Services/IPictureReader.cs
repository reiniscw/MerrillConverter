using System.Windows.Media.Imaging;
using MerrillConverter.Core.Histogram;

namespace MerrillConverter.App.Services;

/// <summary>
/// Reads the preview and the histogram of a file for display (SRS-UI-026,
/// SRS-UI-027). Both take some tenths of a second and are called on threads
/// of their own. A test replaces it with a stand-in.
/// </summary>
public interface IPictureReader
{
    /// <summary>
    /// Reads the camera image, reduced, upright and in sRGB. The image is
    /// frozen, so that the thread of the user interface can show it.
    /// </summary>
    /// <param name="path">The full path of the X3F file.</param>
    /// <param name="cancellationToken">Ends the work when the preview is no longer needed.</param>
    /// <returns>The preview; <see langword="null"/> when the camera image cannot be read or decoded (SRS-UI-031).</returns>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    BitmapSource? ReadPreview(string path, CancellationToken cancellationToken);

    /// <summary>Reads the camera image with all its pixels, upright and in sRGB, for the large preview (SRS-UI-037); frozen as well.</summary>
    /// <param name="path">The full path of the X3F file.</param>
    /// <param name="cancellationToken">Ends the work when the image is no longer needed.</param>
    /// <returns>The image; <see langword="null"/> when the camera image cannot be read or decoded (SRS-UI-038).</returns>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    BitmapSource? ReadLargePreview(string path, CancellationToken cancellationToken);

    /// <summary>Computes the histogram of the raw data.</summary>
    /// <param name="path">The full path of the X3F file.</param>
    /// <param name="cancellationToken">Ends the work when the histogram is no longer needed.</param>
    /// <returns>The histogram; <see langword="null"/> when it cannot be computed (SRS-UI-031).</returns>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    RawHistogram? ComputeHistogram(string path, CancellationToken cancellationToken);
}
