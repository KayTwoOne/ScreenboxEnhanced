using Screenbox.Core.Enums;
using Screenbox.Core.Helpers;
using Screenbox.Core.Services;
using Screenbox.Core.Tests.Helpers;
using Windows.Foundation.Collections;
using Windows.UI;

namespace Screenbox.Core.Tests.Services;

/// <summary>Runs the real settings service over an in-memory store, as LocalSettings needs a packaged app.</summary>
public sealed class SettingsServiceAppearanceTests
{
    [Test]
    public async Task Defaults_AreEmberMediumTilesAndTheGlowOn()
    {
        SettingsService settings = new(new PropertySet());

        await Assert.That(settings.AccentMode).IsEqualTo(AccentOption.Ember);
        await Assert.That(settings.CustomAccent).IsEqualTo(string.Empty);
        await Assert.That(settings.TileSize).IsEqualTo(TileSizeOption.Medium);
        await Assert.That(settings.BackgroundGlow).IsTrue();
    }

    [Test]
    public async Task Defaults_KeepWhatTheUserAlreadyChose()
    {
        PropertySet storage = new()
        {
            ["Appearance/AccentMode"] = (int)AccentOption.Custom,
            ["Appearance/CustomAccent"] = "#2FC47E",
            ["Appearance/TileSize"] = (int)TileSizeOption.Large,
            ["Appearance/BackgroundGlow"] = false,
        };

        SettingsService settings = new(storage);

        await Assert.That(settings.AccentMode).IsEqualTo(AccentOption.Custom);
        await Assert.That(settings.CustomAccent).IsEqualTo("#2FC47E");
        await Assert.That(settings.TileSize).IsEqualTo(TileSizeOption.Large);
        await Assert.That(settings.BackgroundGlow).IsFalse();
    }

    [Test]
    [Arguments("not a colour")]
    [Arguments("#2FC47")]
    [Arguments("#2FC47G")]
    [Arguments("2FC47E")]
    [Arguments("")]
    public async Task CorruptCustomColour_FallsBackToEmber(string stored)
    {
        PropertySet storage = new()
        {
            ["Appearance/AccentMode"] = (int)AccentOption.Custom,
            ["Appearance/CustomAccent"] = stored,
        };

        SettingsService settings = new(storage);

        await Assert.That(AccentPalette.Resolve(settings.AccentMode, settings.CustomAccent, default)).IsEqualTo(AccentPalette.Ember);
    }

    [Test]
    public async Task CustomColourOfTheWrongType_FallsBackToEmber()
    {
        PropertySet storage = new()
        {
            ["Appearance/AccentMode"] = (int)AccentOption.Custom,
            ["Appearance/CustomAccent"] = 42,
        };

        SettingsService settings = new(storage);

        await Assert.That(settings.CustomAccent).IsEqualTo(string.Empty);
        await Assert.That(AccentPalette.Resolve(settings.AccentMode, settings.CustomAccent, default)).IsEqualTo(AccentPalette.Ember);
    }

    [Test]
    public async Task CustomColour_RoundTripsThroughTheStore()
    {
        SettingsService settings = new(new PropertySet())
        {
            AccentMode = AccentOption.Custom,
            CustomAccent = AccentPalette.ToHex(new Color { A = 255, R = 0x2F, G = 0xC4, B = 0x7E }),
        };

        await Assert.That(settings.CustomAccent).IsEqualTo("#2FC47E");
        await Assert.That(AccentPalette.Resolve(settings.AccentMode, settings.CustomAccent, default))
            .IsEqualTo(new Color { A = 255, R = 0x2F, G = 0xC4, B = 0x7E });
    }

    [Test]
    public async Task Resolve_WindowsModeUsesTheWindowsAccentOpaque()
    {
        Color windows = new() { A = 0x80, R = 0x00, G = 0x78, B = 0xD4 };

        await Assert.That(AccentPalette.Resolve(AccentOption.Windows, "#2FC47E", windows))
            .IsEqualTo(new Color { A = 255, R = 0x00, G = 0x78, B = 0xD4 });
    }

    [Test]
    public async Task Resolve_EmberModeIgnoresAStoredCustomColour()
    {
        await Assert.That(AccentPalette.Resolve(AccentOption.Ember, "#2FC47E", default)).IsEqualTo(AccentPalette.Ember);
    }

    [Test]
    public async Task Resolve_AnUnknownModeFallsBackToEmber()
    {
        await Assert.That(AccentPalette.Resolve((AccentOption)7, "#2FC47E", default)).IsEqualTo(AccentPalette.Ember);
    }

    [Test]
    public async Task TestSettingsService_HasTheSameDefaults()
    {
        TestSettingsService fake = new();
        SettingsService real = new(new PropertySet());

        await Assert.That(fake.AccentMode).IsEqualTo(real.AccentMode);
        await Assert.That(fake.CustomAccent).IsEqualTo(real.CustomAccent);
        await Assert.That(fake.TileSize).IsEqualTo(real.TileSize);
        await Assert.That(fake.BackgroundGlow).IsEqualTo(real.BackgroundGlow);
        await Assert.That(fake.DiscordEnabled).IsEqualTo(real.DiscordEnabled);
        await Assert.That(fake.DiscordShowArtwork).IsEqualTo(real.DiscordShowArtwork);
        await Assert.That(fake.DiscordShowEpisodeTitle).IsEqualTo(real.DiscordShowEpisodeTitle);
    }

    [Test]
    public async Task DiscordDefaults_AreOffWithArtworkAndEpisodeTitlesOn()
    {
        SettingsService settings = new(new PropertySet());

        await Assert.That(settings.DiscordEnabled).IsFalse();
        await Assert.That(settings.DiscordShowArtwork).IsTrue();
        await Assert.That(settings.DiscordShowEpisodeTitle).IsTrue();
    }
}
