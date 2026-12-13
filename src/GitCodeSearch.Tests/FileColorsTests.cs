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

    [Fact]
    public void FormatsPickedColorsAsHex()
    {
        Assert.Equal("#0A1BFF", ColorDialog.ToHex(Color.FromRgb(0x0A, 0x1B, 0xFF)));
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

        viewModel.ResetFileColorsCommand.Execute(null);
        Assert.Equal(FileColor.Defaults().Select(c => c.Extensions), viewModel.FileColors.Select(c => c.Extensions));
    }
}
