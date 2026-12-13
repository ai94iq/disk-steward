using DiskSteward.Core.Theming;

namespace DiskSteward.App.Features.Settings;

public sealed record ThemeChoice(AppTheme Value, string Label);

public sealed record AccentChoice(string? Value, string Label);

public sealed record LanguageChoice(string Value, string Label);

// Every choice is saved and applied as it is made. A language or digits change needs a restart,
// so the page says that instead of pretending the whole window can rebuild itself.
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsStore _store;
    private readonly IThemeService _theme;
    private bool _loading = true;

    public SettingsViewModel(ISettingsStore store, IThemeService theme, AppSettings settings)
    {
        _store = store;
        _theme = theme;
        ThemeOptions =
        [
            new(AppTheme.System, Tr.Get("Theme_System")),
            new(AppTheme.Light, Tr.Get("Theme_Light")),
            new(AppTheme.Dark, Tr.Get("Theme_Dark")),
        ];
        AccentOptions =
        [
            new(null, Tr.Get("Accent_System")),
            .. AccentPresets.All.Select(preset => new AccentChoice(preset.Hex, Tr.Get($"Accent_{preset.Key}"))),
        ];
        LanguageOptions =
        [
            new("", Tr.Get("Settings_LanguageSystem")),
            new("en-US", "English"),
            new("ar-SA", "العربية"),
        ];
        Theme = ThemeOptions.First(option => option.Value == settings.Theme);
        Accent = AccentOptions.First(option => option.Value == settings.Accent);
        Language = LanguageOptions.First(option => option.Value == settings.Language);
        ArabicIndicDigits = settings.ArabicIndicDigits;
        _loading = false;
    }

    public IReadOnlyList<ThemeChoice> ThemeOptions { get; }

    public IReadOnlyList<AccentChoice> AccentOptions { get; }

    public IReadOnlyList<LanguageChoice> LanguageOptions { get; }

    [ObservableProperty] public partial ThemeChoice Theme { get; set; }
    [ObservableProperty] public partial AccentChoice Accent { get; set; }
    [ObservableProperty] public partial LanguageChoice Language { get; set; }
    [ObservableProperty] public partial bool ArabicIndicDigits { get; set; }
    [ObservableProperty] public partial string? StatusText { get; set; }

    partial void OnThemeChanged(ThemeChoice value) => Persist(restartNeeded: false);

    partial void OnAccentChanged(AccentChoice value) => Persist(restartNeeded: false);

    partial void OnLanguageChanged(LanguageChoice value) => Persist(restartNeeded: true);

    partial void OnArabicIndicDigitsChanged(bool value) => Persist(restartNeeded: true);

    private void Persist(bool restartNeeded)
    {
        if (_loading) return;
        var settings = new AppSettings
        {
            Language = Language.Value,
            ArabicIndicDigits = ArabicIndicDigits,
            Theme = Theme.Value,
            Accent = Accent.Value,
        };
        try
        {
            _store.Save(settings);
            _theme.Apply(settings);
            StatusText = Tr.Get(restartNeeded ? "Settings_Restart" : "Settings_Saved");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = Tr.Get("Settings_SaveFailed");
        }
    }
}
