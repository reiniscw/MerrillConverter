using System.Windows.Markup;

namespace MerrillConverter.App.Resources;

/// <summary>
/// A text of the user interface in XAML, for example
/// <c>Content="{r:Text Command_Start}"</c> with
/// <c>xmlns:r="clr-namespace:MerrillConverter.App.Resources"</c>.
/// </summary>
/// <remarks>
/// The text is taken once when the XAML is loaded; the language does not
/// change while the application runs (OP-96).
/// </remarks>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TextExtension : MarkupExtension
{
    public TextExtension()
    {
    }

    public TextExtension(string key)
    {
        Key = key;
    }

    /// <summary>The key of the text in the resources.</summary>
    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => Texts.Get(Key);
}
