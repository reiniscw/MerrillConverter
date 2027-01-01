namespace MerrillConverter.Core;

/// <summary>
/// Reports inside the library that a file cannot be read or converted, with
/// its cause (section 8.3 of the architecture documentation). The conversion
/// of a file catches it and returns the result "failed" with the cause.
/// </summary>
public sealed class ConversionException : Exception
{
    public ConversionException(CauseCode cause, string message)
        : base(message)
    {
        Cause = cause;
    }

    public ConversionException(CauseCode cause, string message, Exception innerException)
        : base(message, innerException)
    {
        Cause = cause;
    }

    /// <summary>Why the file failed.</summary>
    public CauseCode Cause { get; }
}
