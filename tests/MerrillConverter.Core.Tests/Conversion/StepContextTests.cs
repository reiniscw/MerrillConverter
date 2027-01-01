using Xunit;

namespace MerrillConverter.Core.Tests.Conversion;

/// <summary>Cancellation signal, notes and progress of a step (WP-2.1; SRS-JOB-017, SRS-JOB-019, SRS-JOB-021).</summary>
public class StepContextTests
{
    [Fact]
    public void StepCount_IsTheNumberOfStepsOfSection2()
    {
        Assert.Equal(StepContext.StepCount, Enum.GetValues<ConversionStep>().Length);
    }

    [Fact]
    public void AddNote_SameNoteTwice_IsKeptOnceInOrder()
    {
        var context = new StepContext();

        context.AddNote(NoteCode.BorderCorrectionNotAvailable);
        context.AddNote(NoteCode.AdditionalBorderCorrectionNotAvailable);
        context.AddNote(NoteCode.BorderCorrectionNotAvailable);

        Assert.Equal(new[] { NoteCode.BorderCorrectionNotAvailable, NoteCode.AdditionalBorderCorrectionNotAvailable }, context.Notes);
    }

    [Fact]
    public void AddNote_FromParallelLoop_KeepsEveryNoteOnce()
    {
        var context = new StepContext();
        var notes = Enum.GetValues<NoteCode>();

        Parallel.For(0, 1000, i => context.AddNote(notes[i % notes.Length]));

        Assert.Equal(notes.Length, context.Notes.Count);
        Assert.Equal(notes.Order(), context.Notes.Order());
    }

    [Fact]
    public void ReportProgress_EveryStep_GivesStepAndRisingShareEndingAt1()
    {
        var reports = new List<ConversionProgress>();
        var context = new StepContext(progress: reports.Add);

        foreach (var step in Enum.GetValues<ConversionStep>()) context.ReportProgress(step);

        Assert.Equal(Enum.GetValues<ConversionStep>(), reports.Select(r => r.CompletedStep));
        Assert.Equal(1.0 / StepContext.StepCount, reports[0].Fraction, 12);
        for (int i = 1; i < reports.Count; i++) Assert.True(reports[i].Fraction > reports[i - 1].Fraction);
        Assert.Equal(1.0, reports[^1].Fraction);
    }

    [Fact]
    public void ReportProgress_WithoutReceiver_DoesNothing()
    {
        new StepContext().ReportProgress(ConversionStep.WriteDng);
    }

    [Fact]
    public void CancellationToken_IsTheOneGiven()
    {
        using var source = new CancellationTokenSource();
        var context = new StepContext(source.Token);

        Assert.Equal(source.Token, context.CancellationToken);
        Assert.Equal(source.Token, context.ParallelOptions.CancellationToken);
    }

    [Fact]
    public void ParallelOptions_CancelInsideTheLoop_EndsWithOperationCanceledException()
    {
        using var source = new CancellationTokenSource();
        var context = new StepContext(source.Token);

        // A loop as a step writes it: the body checks the signal once per row.
        Assert.Throws<OperationCanceledException>(() =>
            Parallel.For(0, 10_000, context.ParallelOptions, row =>
            {
                if (row == 50) source.Cancel();
                context.CancellationToken.ThrowIfCancellationRequested();
            }));
    }
}
