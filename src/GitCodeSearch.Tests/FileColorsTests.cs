using GitCodeSearch.Model;
using GitCodeSearch.Utilities;
using GitCodeSearch.ViewModels;
using System;
using System.Linq;
using System.Windows.Media;

namespace GitCodeSearch.Tests;

/// <summary>
/// The file colors are read from the static <see cref="Settings.Current"/>, which these tests replace.
/// </summary>
[Collection(nameof(SettingsCollection))]
public sealed class FileColorsTests : IDisposable
{
    private readonly Settings originalSettings_ = Settings.Current;

    public void Dispose()
    {
        Settings.Current = originalSettings_;
        FileColors.Update(Settings.Current.FileColors, Settings.Current.OtherFilesColor);
    }

    [Theory]
    [InlineData("cs", new[] { ".cs" })]
    [InlineData(".xml; .props", new[] { ".xml", ".props" })]
    [InlineData("*.JS, ts  .Ts", new[] { ".js", ".ts" })]
    [InlineData("  ;; ", new string[0])]
    public void ParsesExtensions(string text, string[] expected)
    {
        Assert.Equal(expected, FileColors.ParseExtensions(text));
    }

    [Theory]
    [InlineData("#1E90FF", 255, 0x1E, 0x90, 0xFF)]
    [InlineData("1e90ff", 255, 0x1E, 0x90, 0xFF)]
    [InlineData(" #801E90FF ", 0x80, 0x1E, 0x90, 0xFF)]
    public void ParsesColors(string text, byte a, byte r, byte g, byte b)
    {
        Assert.True(FileColors.TryParseColor(text, out var color));
        Assert.Equal(Color.FromArgb(a, r, g, b), color);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("blue")]
    public void RejectsInvalidColors(string text)
    {
        Assert.False(FileColors.TryParseColor(text, out _));
    }

    [Fact]
    public void MapsExtensionsToColors()
    {
        FileColors.Update([new(".cs", "#010203"), new("cs; .xml", "#040506")], "#070809");

        Assert.Equal(Color.FromRgb(1, 2, 3), ((SolidColorBrush)FileColors.GetBrush(@"src\Program.CS")).Color);
        Assert.Equal(Color.FromRgb(4, 5, 6), ((SolidColorBrush)FileColors.GetBrush("a/b.xml")).Color);
        Assert.Equal(Color.FromRgb(7, 8, 9), ((SolidColorBrush)FileColors.GetBrush("README")).Color);
        Assert.Equal(Color.FromRgb(7, 8, 9), ((SolidColorBrush)FileColors.GetBrush(null)).Color);
    }

    [Fact]
    public void DefaultsKeepTheFormerColors()
    {
        FileColors.Update(FileColor.Defaults(), FileColor.DefaultOtherFilesColor);

        Assert.Equal(Colors.DodgerBlue, ((SolidColorBrush)FileColors.GetBrush("a.cs")).Color);
        Assert.Equal(Colors.LightCoral, ((SolidColorBrush)FileColors.GetBrush("a.props")).Color);
        Assert.Equal(Colors.Gray, ((SolidColorBrush)FileColors.GetBrush("a.txt")).Color);
    }

    [Fact]
    public void PresetColorsFillTheGridWithValidDistinctColors()
    {
        var presets = SettingsViewModel.PresetColors;

        Assert.Equal(SettingsViewModel.PresetColorColumns * 5, presets.Count);
        Assert.Equal(presets.Count, presets.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(presets, preset => Assert.True(FileColors.TryParseColor(preset, out _), preset));
    }

    private static readonly Color DarkCard = Color.FromRgb(0x2B, 0x2B, 0x2B);

    [Fact]
    public void KeepsColorsWhichAreReadableOnTheBackground()
    {
        var green = Color.FromRgb(0x4A, 0xDE, 0x80);
        var blue = Color.FromRgb(0x25, 0x63, 0xEB);

        Assert.Equal(Colors.LightSkyBlue, FileColors.Readable(Colors.LightSkyBlue, DarkCard));
        Assert.Equal(green, FileColors.Readable(green, DarkCard));
        Assert.Equal(blue, FileColors.Readable(blue, Colors.White));
        // without an application there is no background to adjust to
        Assert.Equal(blue, FileColors.Readable(blue, null));
    }

    [Fact]
    public void LightensDarkColorsOnADarkBackground()
    {
        var blue = Color.FromRgb(0x25, 0x63, 0xEB);
        var readable = FileColors.Readable(blue, DarkCard);

        Assert.True(AccentPalette.ContrastRatio(blue, DarkCard) < FileColors.MinContrast);
        Assert.True(AccentPalette.ContrastRatio(readable, DarkCard) >= FileColors.MinContrast);
        // the same hue, only lighter
        Assert.True(readable.B > readable.R && readable.B > readable.G);
        Assert.True(readable.R > blue.R);
    }

    [Fact]
    public void DarkensLightColorsOnALightBackground()
    {
        var readable = FileColors.Readable(Colors.Gold, Colors.White);

        Assert.True(AccentPalette.ContrastRatio(readable, Colors.White) >= FileColors.MinContrast);
        Assert.True(readable.R < Colors.Gold.R);
    }

    [Fact]
    public void EveryColorOfTheSchemesIsReadableInBothThemes()
    {
        var colors = FileColorScheme.All.SelectMany(s => s.Colors.Select(c => c.Color).Append(s.OtherFilesColor));

        Assert.All(colors, text =>
        {
            Assert.True(FileColors.TryParseColor(text, out var color));
            foreach (var background in new[] { Colors.White, DarkCard })
                Assert.True(AccentPalette.ContrastRatio(FileColors.Readable(color, background), background) >= FileColors.MinContrast, text);
        });
    }

    [Fact]
    public void FormatsPickedColorsAsHex()
    {
        Assert.Equal("#0A1BFF", ColorDialog.ToHex(Color.FromRgb(0x0A, 0x1B, 0xFF)));
    }

    [Fact]
    public void SchemesHaveValidColorsAndDistinctNames()
    {
        Assert.True(FileColorScheme.All.Count >= 5);
        Assert.Equal(FileColorScheme.All.Count, FileColorScheme.All.Select(s => s.Name).Distinct().Count());
        Assert.All(FileColorScheme.All, scheme =>
        {
            Assert.True(FileColors.TryParseColor(scheme.OtherFilesColor, out _), scheme.Name);
            Assert.All(scheme.Colors, c => Assert.True(FileColors.TryParseColor(c.Color, out _), scheme.Name + " " + c.Color));
        });
    }

    [Fact]
    public void PickingASchemeFillsTheColorsAndEditingMakesThemCustom()
    {
        Settings.Current = new Settings();
        var viewModel = new SettingsViewModel();
        Assert.Same(FileColorScheme.Default, viewModel.SelectedScheme);

        var vivid = FileColorScheme.All.Single(s => s.Name == "Vivid");
        viewModel.SelectedScheme = vivid;
        Assert.Same(vivid, viewModel.SelectedScheme);
        Assert.Equal(vivid.Colors.Count, viewModel.FileColors.Count);
        Assert.Equal(vivid.OtherFilesColor, viewModel.OtherFilesColor.Color);

        // the same colors written differently still match
        viewModel.FileColors[0].Color = vivid.Colors[0].Color.ToLowerInvariant();
        viewModel.FileColors[0].Extensions = "*.CS";
        Assert.Same(vivid, viewModel.SelectedScheme);

        viewModel.FileColors[0].Color = "#000000";
        Assert.Null(viewModel.SelectedScheme);
        Assert.True(viewModel.IsCustomScheme);
    }

    [Fact]
    public void InvalidColorDisablesApply()
    {
        Settings.Current = new Settings();
        var viewModel = new SettingsViewModel();

        viewModel.FileColors[0].Color = "#12";
        Assert.False(viewModel.CanApply);

        viewModel.FileColors[0].Color = "#123456";
        Assert.True(viewModel.CanApply);

        viewModel.OtherFilesColor.Color = "gray";
        Assert.False(viewModel.CanApply);
    }

    [Fact]
    public void AddsRemovesAndResetsFileColors()
    {
        Settings.Current = new Settings { FileColors = [new(".cs", "#000000")] };
        var viewModel = new SettingsViewModel();

        viewModel.AddFileColorCommand.Execute(null);
        Assert.Equal(2, viewModel.FileColors.Count);

        viewModel.RemoveFileColorCommand.Execute(viewModel.FileColors[0]);
        Assert.Single(viewModel.FileColors);

        viewModel.SelectedScheme = FileColorScheme.Default;
        Assert.Equal(FileColor.Defaults().Select(c => c.Extensions), viewModel.FileColors.Select(c => c.Extensions));
    }
}
