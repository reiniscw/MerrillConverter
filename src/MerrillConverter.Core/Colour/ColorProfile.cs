namespace MerrillConverter.Core.Colour;

/// <summary>
/// The computed values of the colour profiles that the DNG writer stores:
/// those that all profiles share (SRS-COL-006, SRS-COL-009, SRS-COL-011) and
/// the profiles with what distinguishes them (SRS-COL-019). The camera side of
/// a matrix is the three layers in their order.
/// </summary>
/// <remarks>
/// The fixed values of a profile are not carried here; the writer stores
/// them: <c>CalibrationIlluminant1</c> D65 and no second colour matrix
/// (SRS-COL-008), <c>ProfileToneCurve</c> with <see cref="ToneCurve.Points"/>
/// (SRS-COL-010) and <c>DefaultBlackRender</c> none (SRS-COL-012).
/// </remarks>
public sealed class ColorProfile
{
    private readonly double[] _asShotNeutral;
    private readonly double[] _cameraCalibration1;
    private readonly ProfileVariant[] _additional;

    /// <param name="asShotNeutral">See <see cref="AsShotNeutral"/>; three values.</param>
    /// <param name="cameraCalibration1">See <see cref="CameraCalibration1"/>; nine values.</param>
    /// <param name="baselineExposure">See <see cref="BaselineExposure"/>.</param>
    /// <param name="main">See <see cref="Main"/>.</param>
    /// <param name="additional">See <see cref="Additional"/>.</param>
    /// <exception cref="ArgumentException">A list does not hold the number of values named.</exception>
    public ColorProfile(IReadOnlyList<double> asShotNeutral, IReadOnlyList<double> cameraCalibration1, double baselineExposure,
        ProfileVariant main, params IReadOnlyList<ProfileVariant> additional)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(additional);
        _asShotNeutral = ValueCopy.Exactly(asShotNeutral, 3, nameof(asShotNeutral));
        _cameraCalibration1 = ValueCopy.Exactly(cameraCalibration1, 9, nameof(cameraCalibration1));
        BaselineExposure = baselineExposure;
        Main = main;
        _additional = [.. additional];
    }

    /// <summary><c>AsShotNeutral</c>: the reciprocals of the white balance gains of the shot, per layer (SRS-COL-006).</summary>
    public IReadOnlyList<double> AsShotNeutral => _asShotNeutral;

    /// <summary>
    /// <c>CameraCalibration1</c>: a diagonal matrix with the reciprocals of
    /// the white balance gains for "Overcast" (SRS-COL-009).
    /// </summary>
    public IReadOnlyList<double> CameraCalibration1 => _cameraCalibration1;

    /// <summary><c>BaselineExposure</c> in exposure values (stops): <c>log2(S * g / 0.6)</c> (SRS-COL-011).</summary>
    public double BaselineExposure { get; }

    /// <summary>The main profile, which applies when the DNG is opened: the one of the two switches (SRS-COL-019).</summary>
    public ProfileVariant Main { get; }

    /// <summary>The other profiles, for <c>ExtraCameraProfiles</c>, in the order of SRS-COL-020.</summary>
    public IReadOnlyList<ProfileVariant> Additional => _additional;
}
