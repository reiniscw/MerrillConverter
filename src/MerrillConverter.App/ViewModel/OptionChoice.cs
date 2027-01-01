namespace MerrillConverter.App.ViewModel;

/// <summary>A value that the user can choose in a list, with its text.</summary>
/// <param name="Value">The value.</param>
/// <param name="Text">The text that the list shows.</param>
public sealed record OptionChoice<T>(T Value, string Text)
{
    /// <summary>The text, which a screen reader takes as the name of the choice (SRS-UI-055).</summary>
    public override string ToString() => Text;
}
