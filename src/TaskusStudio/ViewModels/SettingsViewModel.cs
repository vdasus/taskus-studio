using CommunityToolkit.Mvvm.ComponentModel;
using TaskusStudio.Model;

namespace TaskusStudio.ViewModels;

/// <summary>The settings window: edits a copy, applied on OK.</summary>
public sealed partial class SettingsViewModel(AppSettings settings) : ObservableObject
{
    [ObservableProperty] private string taskusPath = settings.TaskusPath;
    [ObservableProperty] private string secretsPath = settings.SecretsPath;
    [ObservableProperty] private ThemeChoice theme = settings.Theme;

    public bool Accepted { get; set; }

    public string FilePath => settings.FilePath;

    public IReadOnlyList<ThemeChoice> Themes { get; } = Enum.GetValues<ThemeChoice>();

    public void Apply()
    {
        settings.TaskusPath = TaskusPath.Trim();
        // The protected copy is found from the plain name; given the .sec name, both names would be one file.
        var secrets = SecretsPath.Trim();
        settings.SecretsPath = Path.GetExtension(secrets).Equals(".sec", StringComparison.OrdinalIgnoreCase) ? Path.ChangeExtension(secrets, ".yaml") : secrets;
        settings.Theme = Theme;
        settings.Save();
    }
}
