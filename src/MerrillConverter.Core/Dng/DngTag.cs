namespace MerrillConverter.Core.Dng;

/// <summary>The tags of TIFF 6.0, EXIF 2.3 and DNG 1.4 that the DNG writer uses.</summary>
internal static class DngTag
{
    // TIFF 6.0
    public const ushort NewSubFileType = 254;
    public const ushort ImageWidth = 256;
    public const ushort ImageLength = 257;
    public const ushort BitsPerSample = 258;
    public const ushort Compression = 259;
    public const ushort PhotometricInterpretation = 262;
    public const ushort Make = 271;
    public const ushort Model = 272;
    public const ushort StripOffsets = 273;
    public const ushort Orientation = 274;
    public const ushort SamplesPerPixel = 277;
    public const ushort RowsPerStrip = 278;
    public const ushort StripByteCounts = 279;
    public const ushort PlanarConfiguration = 284;
    public const ushort Software = 305;
    public const ushort DateTime = 306;
    public const ushort SubIfds = 330;
    public const ushort YCbCrCoefficients = 529;
    public const ushort YCbCrSubSampling = 530;
    public const ushort YCbCrPositioning = 531;
    public const ushort ReferenceBlackWhite = 532;
    public const ushort ExifIfd = 34665;

    // EXIF 2.3
    public const ushort ExposureTime = 33434;
    public const ushort FNumber = 33437;
    public const ushort ExposureProgram = 34850;
    public const ushort PhotographicSensitivity = 34855;
    public const ushort ExifVersion = 36864;
    public const ushort DateTimeOriginal = 36867;
    public const ushort DateTimeDigitized = 36868;
    public const ushort ExposureBiasValue = 37380;
    public const ushort MeteringMode = 37383;
    public const ushort Flash = 37385;
    public const ushort FocalLength = 37386;
    public const ushort WhiteBalance = 41987;
    public const ushort FocalLengthIn35mmFilm = 41989;
    public const ushort BodySerialNumber = 42033;
    public const ushort LensSpecification = 42034;

    // DNG 1.4
    public const ushort DngVersion = 50706;
    public const ushort DngBackwardVersion = 50707;
    public const ushort UniqueCameraModel = 50708;
    public const ushort BlackLevel = 50714;
    public const ushort WhiteLevel = 50717;
    public const ushort ColorMatrix1 = 50721;
    public const ushort CameraCalibration1 = 50723;
    public const ushort AsShotNeutral = 50728;
    public const ushort BaselineExposure = 50730;
    public const ushort CameraSerialNumber = 50735;
    public const ushort LensInfo = 50736;
    public const ushort ChromaBlurRadius = 50737;
    public const ushort CalibrationIlluminant1 = 50778;
    public const ushort OriginalRawFileName = 50827;
    public const ushort ActiveArea = 50829;
    public const ushort ExtraCameraProfiles = 50933;
    public const ushort ProfileName = 50936;
    public const ushort ProfileHueSatMapDims = 50937;
    public const ushort ProfileHueSatMapData1 = 50938;
    public const ushort ProfileToneCurve = 50940;
    public const ushort ForwardMatrix1 = 50964;
    public const ushort PreviewColorSpace = 50970;
    public const ushort DefaultBlackRender = 51110;
}
