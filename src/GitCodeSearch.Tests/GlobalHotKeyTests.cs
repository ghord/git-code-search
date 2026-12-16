using GitCodeSearch.Utilities;
using System.Windows.Input;

namespace GitCodeSearch.Tests;

public class GlobalHotKeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+F", ModifierKeys.Control | ModifierKeys.Alt, Key.F)]
    [InlineData(" ctrl + shift + f12 ", ModifierKeys.Control | ModifierKeys.Shift, Key.F12)]
    [InlineData("Win+Shift+1", ModifierKeys.Windows | ModifierKeys.Shift, Key.D1)]
    [InlineData("Control+Space", ModifierKeys.Control, Key.Space)]
    public void ParsesShortcuts(string text, ModifierKeys modifiers, Key key)
    {
        Assert.True(HotKey.TryParse(text, out var hotKey));
        Assert.Equal(new HotKey(modifiers, key), hotKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("F")]
    [InlineData("Shift+F")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+F+G")]
    [InlineData("Ctrl+Nothing")]
    public void RejectsWhatIsNoShortcut(string? text)
    {
        Assert.False(HotKey.TryParse(text, out _));
    }

    [Theory]
    [InlineData("Ctrl+Alt+F")]
    [InlineData("Ctrl+Alt+Shift+Win+F5")]
    [InlineData("Alt+1")]
    public void WritesWhatItReads(string text)
    {
        Assert.True(HotKey.TryParse(text, out var hotKey));
        Assert.Equal(text, hotKey.ToString());
    }

    [Theory]
    [InlineData(null, false, null)]
    [InlineData("  \r\n \t", false, null)]
    [InlineData("  LibraryImport  ", false, "LibraryImport")]
    [InlineData("\r\n  first line\r\nsecond line", false, "first line")]
    [InlineData("Foo.Bar(x)", true, @"Foo\.Bar\(x\)")]
    [InlineData(@"a\b [c] {d} ^$|?*+", true, @"a\\b \[c\] \{d\} \^\$\|\?\*\+")]
    public void PreparesTheClipboardText(string? clipboard, bool isRegex, string? expected)
    {
        Assert.Equal(expected, ClipboardSearchText.Prepare(clipboard, isRegex));
    }

    [Fact]
    public void CutsALongClipboardText()
    {
        var text = ClipboardSearchText.Prepare(new string('x', 500), isRegex: false);

        Assert.Equal(ClipboardSearchText.MaxLength, text?.Length);
    }
}
