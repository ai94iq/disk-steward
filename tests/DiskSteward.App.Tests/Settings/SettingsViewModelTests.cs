using DiskSteward.App.Localization;
using DiskSteward.App.Features.Settings;
using DiskSteward.App.Hosting;
using DiskSteward.App.Services;
using NSubstitute;

namespace DiskSteward.App.Tests.Settings;

public sealed class SettingsViewModelTests
{
    private readonly ISettingsStore _store = Substitute.For<ISettingsStore>();
    private readonly IThemeService _theme = Substitute.For<IThemeService>();

    private SettingsViewModel Create(AppSettings? settings = null) => new(_store, _theme, settings ?? new AppSettings());

    [Fact]
    public void Opening_the_page_saves_nothing()
    {
        _ = Create(new AppSettings { Theme = AppTheme.Dark, Accent = "#107C10" });

        _store.DidNotReceiveWithAnyArgs().Save(default!);
        Assert.Equal(AppTheme.Dark, Create(new AppSettings { Theme = AppTheme.Dark }).Theme.Value);
    }

    [Fact]
    public void A_theme_choice_is_saved_and_applied_at_once()
    {
        var vm = Create();

        vm.Theme = vm.ThemeOptions.Single(option => option.Value == AppTheme.Dark);

        _store.Received(1).Save(Arg.Is<AppSettings>(s => s.Theme == AppTheme.Dark));
        _theme.Received(1).Apply(Arg.Is<AppSettings>(s => s.Theme == AppTheme.Dark));
        Assert.Equal(Tr.Get("Settings_Saved"), vm.StatusText);
    }

    [Fact]
    public void An_accent_choice_is_saved_as_its_hex()
    {
        var vm = Create();

        vm.Accent = vm.AccentOptions.Single(option => option.Value == "#107C10");

        _store.Received(1).Save(Arg.Is<AppSettings>(s => s.Accent == "#107C10"));
    }

    [Fact]
    public void A_language_choice_asks_for_a_restart()
    {
        var vm = Create();

        vm.Language = vm.LanguageOptions.Single(option => option.Value == "ar-SA");

        _store.Received(1).Save(Arg.Is<AppSettings>(s => s.Language == "ar-SA"));
        Assert.Equal(Tr.Get("Settings_Restart"), vm.StatusText);
    }

    [Fact]
    public void Arabic_indic_digits_are_saved_and_ask_for_a_restart()
    {
        var vm = Create();

        vm.ArabicIndicDigits = true;

        _store.Received(1).Save(Arg.Is<AppSettings>(s => s.ArabicIndicDigits));
        Assert.Equal(Tr.Get("Settings_Restart"), vm.StatusText);
    }

    [Fact]
    public void A_failed_save_says_so()
    {
        var vm = Create();
        _store.When(store => store.Save(Arg.Any<AppSettings>())).Throw(new IOException("disk full"));

        vm.Theme = vm.ThemeOptions.Single(option => option.Value == AppTheme.Light);

        Assert.Equal(Tr.Get("Settings_SaveFailed"), vm.StatusText);
    }
}
