using Xunit;

namespace MerrillConverter.Core.Tests.Conversion;

/// <summary>The result of a file with its cause and notes (WP-2.1; SRS-JOB-018, SRS-JOB-019).</summary>
public class ConversionResultTests
{
    [Fact]
    public void Converted_WithoutNotes_HasNoCauseAndNoNote()
    {
        var result = ConversionResult.Converted();

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.Null(result.Cause);
        Assert.Null(result.CauseMessage);
        Assert.Empty(result.Notes);
    }

    [Fact]
    public void Converted_WithNotes_KeepsEachNoteOnceInItsOrder()
    {
        var result = ConversionResult.Converted(
        [
            NoteCode.IsoValuesNotAvailable,
            NoteCode.BorderCorrectionNotAvailable,
            NoteCode.IsoValuesNotAvailable,
        ]);

        Assert.Equal(new[] { NoteCode.IsoValuesNotAvailable, NoteCode.BorderCorrectionNotAvailable }, result.Notes);
        Assert.Null(result.Cause);
    }

    [Fact]
    public void Converted_NotesGiven_AreCopied()
    {
        var notes = new List<NoteCode> { NoteCode.ColorModeMatrixNotAvailable };
        var result = ConversionResult.Converted(notes);
        notes.Add(NoteCode.IsoValuesNotAvailable);

        Assert.Equal(new[] { NoteCode.ColorModeMatrixNotAvailable }, result.Notes);
    }

    [Fact]
    public void Failed_CarriesCauseAndMessageAndNoNote()
    {
        var result = ConversionResult.Failed(CauseCode.WriteFailed, "Disk full.");

        Assert.Equal(ResultStatus.Failed, result.Status);
        Assert.Equal(CauseCode.WriteFailed, result.Cause);
        Assert.Equal("Disk full.", result.CauseMessage);
        Assert.Empty(result.Notes);
    }

    [Fact]
    public void Failed_WithoutMessage_HasNoMessage()
    {
        var result = ConversionResult.Failed(CauseCode.OvercastGainsMissing);

        Assert.Equal(CauseCode.OvercastGainsMissing, result.Cause);
        Assert.Null(result.CauseMessage);
    }

    [Fact]
    public void SkippedAndCancelled_HaveNoCauseAndNoNote()
    {
        foreach (var (result, status) in new[]
                 {
                     (ConversionResult.Skipped(@"C:\DNG\a.dng"), ResultStatus.Skipped),
                     (ConversionResult.Cancelled(), ResultStatus.Cancelled),
                 })
        {
            Assert.Equal(status, result.Status);
            Assert.Null(result.Cause);
            Assert.Null(result.CauseMessage);
            Assert.Empty(result.Notes);
        }
    }

    [Fact]
    public void OnlySkipped_CarriesThePathOfTheExistingFile()
    {
        Assert.Equal(@"C:\DNG\a.dng", ConversionResult.Skipped(@"C:\DNG\a.dng").ExistingFile);
        Assert.Null(ConversionResult.Converted().ExistingFile);
        Assert.Null(ConversionResult.Cancelled().ExistingFile);
        Assert.Null(ConversionResult.Failed(CauseCode.WriteFailed, "Disk full.").ExistingFile);
    }

    [Fact]
    public void OnlyConverted_TakesThePathOfTheWrittenFile()
    {
        ConversionResult converted = ConversionResult.Converted([NoteCode.IsoValuesNotAvailable]).WithWrittenFile(@"C:\DNG\a (1).dng");

        Assert.Equal((ResultStatus.Converted, @"C:\DNG\a (1).dng", null), (converted.Status, converted.WrittenFile, converted.ExistingFile));
        Assert.Equal([NoteCode.IsoValuesNotAvailable], converted.Notes);
        ConversionResult[] others = [ConversionResult.Skipped(@"C:\DNG\a.dng"), ConversionResult.Cancelled(), ConversionResult.Failed(CauseCode.WriteFailed)];
        Assert.All(others, other => Assert.Same(other, other.WithWrittenFile(@"C:\DNG\b.dng")));
        Assert.All(others, other => Assert.Null(other.WrittenFile));
    }

    [Fact]
    public void ConversionException_CarriesItsCause()
    {
        var inner = new IOException("Access denied.");
        var exception = new ConversionException(CauseCode.WriteFailed, "The DNG cannot be written.", inner);

        Assert.Equal(CauseCode.WriteFailed, exception.Cause);
        Assert.Same(inner, exception.InnerException);
    }
}
