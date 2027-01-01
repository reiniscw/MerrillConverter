using System.Windows.Markup;

namespace MerrillConverter.App.Resources;

/// <summary>A tooltip that names a command and its key, for example "Help (F1)" (SRS-UI-049).</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class ShortcutTextExtension(string key, string shortcut) : MarkupExtension
{
    /// <summary>The key of the text of the command in the resources.</summary>
    [ConstructorArgument("key")]
    public string Key { get; set; } = key;

    /// <summary>The key of the text of the shortcut in the resources.</summary>
    [ConstructorArgument("shortcut")]
    public string Shortcut { get; set; } = shortcut;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_Shortcut"), Texts.Get(Key), Texts.Get(Shortcut));
}
