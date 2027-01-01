namespace MerrillConverter.App.Services;

/// <summary>Reads and writes the settings of the application (section 8.7 of the architecture documentation).</summary>
public interface ISettingsStore
{
    /// <summary>
    /// Reads the settings. A missing or unreadable file gives the values of a
    /// fresh installation; a missing or unreadable entry gives the value of a
    /// fresh installation for this entry (SRS-SET-005).
    /// </summary>
    AppSettings Load();

    /// <summary>
    /// Stores a change of the settings (SRS-SET-004). The change is applied to
    /// the settings as they are stored at this moment, so that what a second
    /// window of the application has stored meanwhile stays. The folder is
    /// created when it does not exist. Exceptions of the file system are
    /// passed on; the stored settings are then as they were.
    /// </summary>
    /// <param name="change">Gives the changed settings.</param>
    /// <param name="fallback">The settings to which the change is applied when no stored settings can be read.</param>
    void Save(Func<AppSettings, AppSettings> change, AppSettings fallback);
}
