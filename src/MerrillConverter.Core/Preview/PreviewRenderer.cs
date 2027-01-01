using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Jpeg;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Preview;

/// <summary>
/// The step "compute the preview images" (step 10 of section 2 of the SRS,
/// section 3.5): renders the small preview image and the JPEG preview image
/// from the layer values after all processing steps.
/// </summary>
public static class PreviewRenderer
{
    /// <summary>The longest side of the small preview image (SRS-PRV-003).</summary>
    public const int SmallImageLongSide = 256;

    /// <summary>The shortest length of the longer side of the JPEG preview image (SRS-PRV-004).</summary>
    public const int JpegImageLongSide = 1024;

    /// <summary>From linear ProPhoto RGB to CIE XYZ (D65), adapted from D50 by the Bradford method.</summary>
    private static readonly double[] ProPhotoToXyz =
        Matrix3.Multiply(Matrix3.Inverse(Matrix3.BradfordD65ToD50)!, Matrix3.ProPhotoToXyz);

    /// <summary>The inverse of <see cref="ProPhotoToXyz"/>.</summary>
    private static readonly double[] XyzToProPhoto = Matrix3.Inverse(ProPhotoToXyz)!;

    /// <summary>
    /// Renders both preview images of the active area (SRS-PRV-003 to
    /// SRS-PRV-005, SRS-PRV-007 to SRS-PRV-009) and encodes the larger one as
    /// a baseline JPEG (SRS-PRV-011). The raw image is not changed. The
    /// images are not rotated (SRS-PRV-010).
    /// </summary>
    /// <param name="image">The layer values after all processing steps.</param>
    /// <param name="activeArea">The active area in <paramref name="image"/>.</param>
    /// <param name="levels">Black level and white level of <paramref name="image"/>.</param>
    /// <param name="colors">White balance gains, ISO scaling and the matrix <c>M</c> of the shot.</param>
    /// <param name="borderCorrection">The border correction tables, or null when they are not available (SRS-PRC-014).</param>
    /// <param name="blueToneAdjustment">Whether the hues are shifted as by the hue table of the DNG (SRS-PRV-015).</param>
    /// <param name="context">Cancellation signal of the conversion.</param>
    /// <exception cref="ArgumentException">The active area does not lie inside the image.</exception>
    /// <exception cref="OperationCanceledException">The conversion was cancelled.</exception>
    public static PreviewImages Render(RawImage image, PixelRectangle activeArea, BlackAndWhiteLevel levels,
        ColorValues colors, BorderCorrectionTables? borderCorrection, bool blueToneAdjustment, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var small = RenderImage(image, activeArea, levels, colors, borderCorrection,
            GetSmallImageFactor(activeArea.Width, activeArea.Height), blueToneAdjustment, context);
        var large = RenderImage(image, activeArea, levels, colors, borderCorrection,
            GetJpegImageFactor(activeArea.Width, activeArea.Height), blueToneAdjustment, context);

        context.CancellationToken.ThrowIfCancellationRequested();
        byte[] jpeg = BaselineJpegEncoder.Encode(large.Pixels, large.Width, large.Height);
        return new PreviewImages(small, new JpegImage(large.Width, large.Height, jpeg));
    }

    /// <summary>
    /// The factor by which the active area is reduced for the small preview
    /// image: the smallest whole factor with which the longer side of the
    /// reduced image is at most 256 pixels (SRS-PRV-003). The reduced image
    /// has <c>width / factor</c> x <c>height / factor</c> pixels, rounded
    /// down (SRS-PRV-005).
    /// </summary>
    /// <param name="width">Width of the active area in pixels.</param>
    /// <param name="height">Height of the active area in pixels.</param>
    public static int GetSmallImageFactor(int width, int height)
    {
        int longer = LongerSide(width, height);
        int factor = 1;
        while (longer / factor > SmallImageLongSide) factor++;
        return factor;
    }

    /// <summary>
    /// The factor by which the active area is reduced for the JPEG preview
    /// image: the largest whole factor with which the longer side of the
    /// reduced image is at least 1024 pixels; 1 when the active area is
    /// smaller (SRS-PRV-004). The reduced image has <c>width / factor</c> x
    /// <c>height / factor</c> pixels, rounded down (SRS-PRV-005).
    /// </summary>
    /// <param name="width">Width of the active area in pixels.</param>
    /// <param name="height">Height of the active area in pixels.</param>
    public static int GetJpegImageFactor(int width, int height) =>
        Math.Max(1, LongerSide(width, height) / JpegImageLongSide);

    /// <summary>
    /// Renders the active area reduced by a whole factor into an 8-bit sRGB
    /// image (SRS-PRV-005, SRS-PRV-007 to SRS-PRV-009).
    /// </summary>
    /// <remarks>
    /// <para>
    /// A pixel of the result stands for <c>factor</c> x <c>factor</c> pixels
    /// of the active area; columns and rows at the right and bottom edge that
    /// do not fill a whole pixel are left out. Its layer values are the means
    /// of these pixels. Then, for each pixel: normalised layer values
    /// <c>(mean - black level) / (white level - black level)</c>; multiplied
    /// by the border correction at the centre of the pixels it stands for;
    /// multiplied by the white balance gain and the ISO scaling; limited to
    /// the smallest white balance gain multiplied by the ISO scaling; to
    /// linear ProPhoto RGB with <c>M</c>; with the blue tone adjustment the
    /// shift of the hue (SRS-PRV-015); divided by the camera white; the tone
    /// curve, which keeps the hue (<see cref="PreviewToneCurve.Apply"/>); to
    /// linear sRGB; the sRGB curve.
    /// </para>
    /// <para>
    /// The rows are rendered in parallel; the raw image is only read.
    /// </para>
    /// </remarks>
    /// <param name="image">The layer values after all processing steps.</param>
    /// <param name="activeArea">The active area in <paramref name="image"/>.</param>
    /// <param name="levels">Black level and white level of <paramref name="image"/>.</param>
    /// <param name="colors">White balance gains, ISO scaling and the matrix <c>M</c> of the shot.</param>
    /// <param name="borderCorrection">The border correction tables, or null when they are not available.</param>
    /// <param name="factor">The reduction factor, at least 1 and at most the shorter side of the active area.</param>
    /// <param name="blueToneAdjustment">Whether the hues are shifted as by the hue table of the DNG (SRS-PRV-015).</param>
    /// <param name="context">Cancellation signal of the conversion.</param>
    /// <exception cref="ArgumentException">The active area does not lie inside the image.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The factor is less than 1 or leaves no pixel.</exception>
    /// <exception cref="OperationCanceledException">The conversion was cancelled.</exception>
    public static RgbImage RenderImage(RawImage image, PixelRectangle activeArea, BlackAndWhiteLevel levels,
        ColorValues colors, BorderCorrectionTables? borderCorrection, int factor, bool blueToneAdjustment, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(colors);
        ArgumentNullException.ThrowIfNull(context);
        if (activeArea.Right > image.Width || activeArea.Bottom > image.Height)
            throw new ArgumentException(
                $"The active area ({activeArea.Left}, {activeArea.Top}, {activeArea.Right}, {activeArea.Bottom}) does not lie inside the image of {image.Width} x {image.Height} pixels.",
                nameof(activeArea));
        ArgumentOutOfRangeException.ThrowIfLessThan(factor, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(factor, Math.Min(activeArea.Width, activeArea.Height));

        int width = activeArea.Width / factor, height = activeArea.Height / factor;
        var renderer = new Renderer(image, activeArea, levels, colors, borderCorrection, factor, width, blueToneAdjustment);
        var pixels = new byte[width * height * 3];
        Parallel.For(0, height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            renderer.RenderRow(row, pixels.AsSpan(row * width * 3, width * 3));
        });
        return new RgbImage(width, height, pixels);
    }

    private static int LongerSide(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        return Math.Max(width, height);
    }

    /// <summary>The values that every row of one rendering needs.</summary>
    private sealed class Renderer
    {
        private readonly ushort[] _data;
        private readonly int _imageWidth, _imageHeight, _left, _top, _factor, _width;
        private readonly double _count;
        private readonly double[] _black = new double[3];
        private readonly double[] _range = new double[3];
        private readonly double[] _gains = new double[3];
        private readonly double _isoScaling, _limit;
        private readonly BorderCorrectionTable[]? _tables;

        // From the limited layer values to linear ProPhoto RGB and from there to linear sRGB.
        private readonly double[] _toProPhoto, _proPhotoToSrgb;
        private readonly bool _blueToneAdjustment;

        public Renderer(RawImage image, PixelRectangle activeArea, BlackAndWhiteLevel levels, ColorValues colors,
            BorderCorrectionTables? borderCorrection, int factor, int width, bool blueToneAdjustment)
        {
            _data = image.Data;
            _imageWidth = image.Width;
            _imageHeight = image.Height;
            _left = activeArea.Left;
            _top = activeArea.Top;
            _factor = factor;
            _width = width;
            _count = factor * factor;
            for (int k = 0; k < 3; k++)
            {
                _black[k] = levels.BlackLevel[k];
                _range[k] = levels.WhiteLevel[k] - levels.BlackLevel[k];
                _gains[k] = colors.WhiteBalanceGains[k];
            }
            _isoScaling = colors.IsoScaling;
            _limit = _gains.Min() * _isoScaling;
            _tables = borderCorrection is null ? null : [.. borderCorrection.Layers];
            _toProPhoto = Matrix3.Multiply(XyzToProPhoto, colors.CameraToXyz);
            _proPhotoToSrgb = Matrix3.Multiply(Matrix3.XyzToSrgb, ProPhotoToXyz);
            _blueToneAdjustment = blueToneAdjustment;
        }

        public void RenderRow(int row, Span<byte> output)
        {
            int factor = _factor, stride = _imageWidth * 3;
            int firstRow = _top + row * factor;
            double relativeY = (_top + (row + 0.5) * factor) / _imageHeight;
            Span<double> value = stackalloc double[3];

            for (int column = 0; column < _width; column++)
            {
                // Sums of the layer values of the pixels this pixel stands for.
                long sum0 = 0, sum1 = 0, sum2 = 0;
                int start = firstRow * stride + (_left + column * factor) * 3;
                for (int r = 0; r < factor; r++)
                {
                    var block = _data.AsSpan(start + r * stride, factor * 3);
                    for (int i = 0; i < block.Length; i += 3)
                    {
                        sum0 += block[i];
                        sum1 += block[i + 1];
                        sum2 += block[i + 2];
                    }
                }
                value[0] = (sum0 / _count - _black[0]) / _range[0];
                value[1] = (sum1 / _count - _black[1]) / _range[1];
                value[2] = (sum2 / _count - _black[2]) / _range[2];

                if (_tables is not null)
                {
                    double relativeX = (_left + (column + 0.5) * factor) / _imageWidth;
                    for (int k = 0; k < 3; k++) value[k] *= _tables[k].Interpolate(relativeX, relativeY);
                }
                for (int k = 0; k < 3; k++) value[k] = Math.Min(value[k] * _gains[k] * _isoScaling, _limit);

                var (red, green, blue) = Multiply(_toProPhoto, value[0], value[1], value[2]);
                if (_blueToneAdjustment) BlueToneAdjustment.ShiftHue(ref red, ref green, ref blue);
                red /= ToneCurve.CameraWhite;
                green /= ToneCurve.CameraWhite;
                blue /= ToneCurve.CameraWhite;
                PreviewToneCurve.Apply(ref red, ref green, ref blue);
                (red, green, blue) = Multiply(_proPhotoToSrgb, red, green, blue);

                var pixel = output.Slice(column * 3, 3);
                pixel[0] = PreviewToneCurve.EncodeSrgb(red);
                pixel[1] = PreviewToneCurve.EncodeSrgb(green);
                pixel[2] = PreviewToneCurve.EncodeSrgb(blue);
            }
        }

        private static (double, double, double) Multiply(double[] m, double x, double y, double z) =>
        (
            m[0] * x + m[1] * y + m[2] * z,
            m[3] * x + m[4] * y + m[5] * z,
            m[6] * x + m[7] * y + m[8] * z
        );
    }
}
