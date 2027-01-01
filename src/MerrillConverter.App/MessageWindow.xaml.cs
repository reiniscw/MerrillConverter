using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using MerrillConverter.Core.Dng;

namespace MerrillConverter.App;

/// <summary>
/// A message or a question of the application (SRS-UI-052), in place of the
/// message box of Windows, which does not follow the dark mode. Enter and Esc
/// choose the answer that leaves everything as it is; Ctrl+C copies the text,
/// as in the message box of Windows.
/// </summary>
public partial class MessageWindow : Window
{
    /// <param name="title">The heading; <see langword="null"/> for none.</param>
    /// <param name="message">The text.</param>
    /// <param name="accept">The answer that agrees; <see langword="null"/> for a message, which has only one button.</param>
    /// <param name="decline">The answer that leaves everything as it is, or the button of a message.</param>
    public MessageWindow(string? title, string message, string? accept, string decline)
    {
        InitializeComponent();
        Title = DngWriter.ApplicationName;
        Heading.Text = title ?? string.Empty;
        Heading.Visibility = title is null ? Visibility.Collapsed : Visibility.Visible;
        Message.Text = message;
        AcceptButton.Content = accept;
        AcceptButton.Visibility = accept is null ? Visibility.Collapsed : Visibility.Visible;
        DeclineButton.Content = decline;

        // A screen reader reads the text together with the button that has the focus.
        AutomationProperties.SetHelpText(DeclineButton, title is null ? message : $"{title} {message}");
        Loaded += (_, _) => DeclineButton.Focus();
    }

    /// <summary>Shows the window over another one and waits for the answer.</summary>
    /// <returns>Whether the user agreed.</returns>
    public bool ShowOver(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        // Without a window on the screen there is nothing to stand over.
        if (owner.IsVisible)
        {
            Owner = owner;
        }

        WindowStartupLocation = owner.IsVisible && owner.WindowState != WindowState.Minimized
            ? WindowStartupLocation.CenterOwner
            : WindowStartupLocation.CenterScreen;
        return ShowDialog() == true;
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCopy(object sender, ExecutedRoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(Heading.Text.Length == 0 ? Message.Text : Heading.Text + Environment.NewLine + Environment.NewLine + Message.Text);
        }
        catch (ExternalException)
        {
            // Another application uses the clipboard at this moment.
        }
    }
}
