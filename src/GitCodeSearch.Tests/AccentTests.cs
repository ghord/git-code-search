using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using System;
using System.Linq;
using System.Windows.Media;

namespace GitCodeSearch.Tests;

public class AccentPaletteTests
{
    private static readonly Color Blue = Color.FromRgb(0x00, 0x66, 0xCF);
    private static readonly Color Yellow = Color.FromRgb(0xFA, 0xCC, 0x15);

    [Fact]
    public void WhiteTextOnADarkAccent()
    {
        Assert.Equal(Colors.White, AccentPalette.Create(Blue, dark: false, Colors.White).OnAccent);
    }

    [Fact]
    public void DarkTextOnALightAccent()
    {
        Assert.Equal(AccentPalette.DarkText, AccentPalette.Create(Yellow, dark: false, Colors.White).OnAccent);
    }

    [Theory]
    [InlineData("#00838F")]
    [InlineData("#2E7D32")]
    [InlineData("#6B46C1")]
    [InlineData("#C2185B")]
    [InlineData("#C62828")]
    [InlineData("#C2410C")]
    [InlineData("#4B5563")]
    public void PresetsKeepWhiteText(string preset)
    {
        Assert.True(FileColors.TryParseColor(preset, out var color));
        Assert.Equal(Colors.White, AccentPalette.Create(color, dark: false, Colors.White).OnAccent);
    }

    [Fact]
    public void ShadesAreDarkerAndLighter()
    {
        var palette = AccentPalette.Create(Blue, dark: false, Colors.White);

        Assert.True(Luminance(palette.Pressed) < Luminance(palette.Accent));
        Assert.True(Luminance(palette.Border) < Luminance(palette.Accent));
        Assert.True(Luminance(palette.Hover) > Luminance(palette.Accent));
    }

    [Fact]
    public void SelectionIsAFaintAccentOnTheBackground()
    {
        var light = AccentPalette.Create(Blue, dark: false, Colors.White).Selection;
        var dark = AccentPalette.Create(Blue, dark: true, Color.FromRgb(0x20, 0x20, 0x20)).Selection;

        Assert.True(AccentPalette.ContrastRatio(light, Colors.White) < 1.3);
        Assert.True(AccentPalette.ContrastRatio(dark, Color.FromRgb(0x20, 0x20, 0x20)) < 2);
        Assert.True(dark.B > dark.R, "the dark selection is tinted by the blue");
    }

    [Fact]
    public void FocusStandsOutInBothThemes()
    {
        Assert.True(Luminance(AccentPalette.Create(Blue, dark: false, Colors.White).Focus) < Luminance(Blue));
        Assert.True(Luminance(AccentPalette.Create(Blue, dark: true, Colors.Black).Focus) > Luminance(Blue));
    }

    [Fact]
    public void TransparentAccentIsMadeOpaque()
    {
        var palette = AccentPalette.Create(Color.FromArgb(0x40, 0x00, 0x66, 0xCF), dark: false, Colors.White);

        Assert.Equal(255, palette.Accent.A);
    }

    [Fact]
    public void ContrastRatioOfBlackOnWhiteIs21()
    {
        Assert.Equal(21, AccentPalette.ContrastRatio(Colors.Black, Colors.White), 3);
        Assert.Equal(1, AccentPalette.ContrastRatio(Blue, Blue), 3);
    }

    private static double Luminance(Color color) => AccentPalette.ContrastRatio(color, Colors.Black);
}

public class AccentSettingTests
{
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    [InlineData("#12")]
    [InlineData("blue-ish")]
    public void NoOrInvalidAccentKeepsTheThemeBlue(string? accent)
    {
        Assert.False(ThemeManager.TryGetAccentColor(accent, out _));
    }

    [Fact]
    public void HexAccentIsParsed()
    {
        Assert.True(ThemeManager.TryGetAccentColor("#2E7D32", out var color));
        Assert.Equal(Color.FromRgb(0x2E, 0x7D, 0x32), color);
    }

    [Fact]
    public void SystemAccentIsTheWindowsAccent()
    {
        Assert.True(ThemeManager.TryGetAccentColor(ThemeManager.SystemAccent, out var color));
        Assert.Equal(System.Windows.SystemColors.AccentColor, color);
    }
}

/// <summary>
/// The view model reads the static <see cref="Settings.Current"/>, which these tests replace.
/// </summary>
[Collection(nameof(SettingsCollection))]
public sealed class AccentSettingsViewModelTests : IDisposable
{
    private readonly Settings originalSettings_ = Settings.Current;

    public void Dispose() => Settings.Current = originalSettings_;

    private static SettingsViewModel Create(string accent)
    {
        Settings.Current = new Settings { AccentColor = accent };
        return new SettingsViewModel();
    }

    private static string[] Selected(SettingsViewModel viewModel) =>
        [.. viewModel.AccentChoices.Append(viewModel.CustomAccent).Where(c => c.IsSelected).Select(c => c.Name)];

    [Fact]
    public void DefaultIsTheBlueOfTheTheme()
    {
        Assert.Equal(["Blue (default)"], Selected(Create("")));
    }

    [Theory]
    [InlineData("#2E7D32")]
    [InlineData("#2e7d32")]
    [InlineData(" #2E7D32 ")]
    public void PresetIsSelectedHoweverItIsWritten(string accent)
    {
        Assert.Equal(["Green"], Selected(Create(accent)));
    }

    [Fact]
    public void SystemAccentIsSelected()
    {
        Assert.Equal(["Windows accent color"], Selected(Create(ThemeManager.SystemAccent)));
    }

    [Fact]
    public void OtherColorIsCustomAndShown()
    {
        var viewModel = Create("#123456");

        Assert.Equal(["Custom color"], Selected(viewModel));
        Assert.Equal(Color.FromRgb(0x12, 0x34, 0x56), ((SolidColorBrush)viewModel.CustomAccent.Brush).Color);
    }

    [Fact]
    public void PickingAPresetSelectsIt()
    {
        var viewModel = Create("#123456");

        viewModel.SetAccentCommand.Execute("#6B46C1");

        Assert.Equal(["Purple"], Selected(viewModel));
        Assert.Equal("#6B46C1", viewModel.AccentColor);
    }
}
