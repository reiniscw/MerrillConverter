using System.Globalization;
using System.Windows;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.Splash;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core.Conversion;

namespace MerrillConverter.App;

/// <summary>
/// Start of the application (section 6.4 of the architecture documentation)
/// and the place where the parts of the application are put together.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// How long the end of the Windows session waits for a run to end.
    /// Windows reports an application that does not answer after 5 seconds.
    /// </summary>
    private static readonly TimeSpan SessionEndTimeout = TimeSpan.FromSeconds(3);

    // The user signs out or Windows shuts down. WPF closes the windows
    // afterwards; a question could not be answered any more (SRS-UI-044).
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);
        if (MainWindow?.DataContext is MainViewModel viewModel)
        {
            viewModel.EndSession(SessionEndTimeout);
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // The splash screen is shown first (SRS-ART-003). The function below
        // runs while it is visible; the window it returns becomes the main
        // window and is shown when the splash screen has been visible for at
        // least 2 seconds (SRS-ART-005).
        StartupSplash.Show(() =>
        {
            // The settings; the values of a fresh installation when the file is
            // missing or cannot be read (SRS-SET-004, SRS-SET-005).
            var settingsStore = new SettingsStore(SettingsStore.DefaultFolder);
            AppSettings settings = settingsStore.Load();

            // The language: the stored one or the one of the Windows display
            // language (SRS-UI-016). It stays fixed until the application ends.
            Texts.Language = Texts.ChooseLanguage(settings.Language, CultureInfo.CurrentUICulture);

            // The main window with the stored options and an empty file list.
            var mainWindow = new MainWindow();
            var dispatcher = mainWindow.Dispatcher;
            mainWindow.DataContext = new MainViewModel(
                settingsStore,
                settings,
                new DialogService(mainWindow),
                new ShotDataReader(),
                new PictureReader(),
                new SystemInformation(),
                new HelpService(AppContext.BaseDirectory),
                new ExplorerService(),
                new FileConverter(),
                action => dispatcher.BeginInvoke(action));
            return mainWindow;
        });
    }
}
