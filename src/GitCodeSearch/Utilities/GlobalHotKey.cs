using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Input;

namespace GitCodeSearch.Utilities;

/// <summary>
/// A key with modifiers, written as in the menus of Windows, e.g. "Ctrl+Alt+F".
/// </summary>
internal readonly record struct HotKey(ModifierKeys Modifiers, Key Key)
{
    public const string Default = "Ctrl+Alt+F";

    /// <summary>
    /// A shortcut for the whole system needs a modifier other than Shift alone, or it would take a key away from typing.
    /// </summary>
    public bool IsValid => !IsModifierKey(Key) && Key != Key.None
        && (Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0;

    public static bool TryParse(string? text, out HotKey hotKey)
    {
        hotKey = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var modifiers = ModifierKeys.None;
        Key key = Key.None;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= ModifierKeys.Control;
                    break;
                case "ALT":
                    modifiers |= ModifierKeys.Alt;
                    break;
                case "SHIFT":
                    modifiers |= ModifierKeys.Shift;
                    break;
                case "WIN":
                case "WINDOWS":
                    modifiers |= ModifierKeys.Windows;
                    break;
                default:
                    if (key != Key.None || !TryParseKey(part, out key))
                        return false;
                    break;
            }
        }

        hotKey = new HotKey(modifiers, key);
        return hotKey.IsValid;
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control))
            parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt))
            parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift))
            parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows))
            parts.Add("Win");
        parts.Add(KeyName(Key));
        return string.Join('+', parts);
    }

    /// <summary>
    /// Digits are named by the digit, not by the name of the key ("D1"), so "Ctrl+Alt+1" reads as it is pressed.
    /// </summary>
    private static string KeyName(Key key) => key is >= Key.D0 and <= Key.D9 ? ((char)('0' + (key - Key.D0))).ToString() : key.ToString();

    private static bool TryParseKey(string text, out Key key)
    {
        if (text.Length == 1 && char.IsAsciiDigit(text[0]))
        {
            key = Key.D0 + (text[0] - '0');
            return true;
        }

        return Enum.TryParse(text, ignoreCase: true, out key) && Enum.IsDefined(key) && !IsModifierKey(key);
    }

    internal static bool IsModifierKey(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
        or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System;
}

/// <summary>
/// A shortcut registered for the whole system (RegisterHotKey): Windows sends WM_HOTKEY to the window when it is pressed in any application.
/// </summary>
internal sealed partial class GlobalHotKeyRegistration(IntPtr window)
{
    public const int WM_HOTKEY = 0x0312;

    private const int Id = 0x4743;
    private const uint MOD_ALT = 0x1;
    private const uint MOD_CONTROL = 0x2;
    private const uint MOD_SHIFT = 0x4;
    private const uint MOD_WIN = 0x8;
    // holding the keys does not repeat the message
    private const uint MOD_NOREPEAT = 0x4000;

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(IntPtr hWnd, int id);

    private bool isRegistered_;

    /// <summary>
    /// Why the shortcut of the settings works not, shown in the settings; empty when it works or is turned off.
    /// </summary>
    public static string Problem { get; private set; } = string.Empty;

    /// <summary>
    /// Registers the shortcut of the settings in place of the one before, or only removes that one when the shortcut is turned off.
    /// </summary>
    public void Update(bool enabled, string? text)
    {
        Unregister();
        Problem = string.Empty;

        if (!enabled)
            return;

        if (!HotKey.TryParse(text, out var hotKey))
        {
            Problem = $"\"{text}\" is not a shortcut; it needs Ctrl, Alt or Win and a key.";
            return;
        }

        uint modifiers = MOD_NOREPEAT;
        if (hotKey.Modifiers.HasFlag(ModifierKeys.Alt))
            modifiers |= MOD_ALT;
        if (hotKey.Modifiers.HasFlag(ModifierKeys.Control))
            modifiers |= MOD_CONTROL;
        if (hotKey.Modifiers.HasFlag(ModifierKeys.Shift))
            modifiers |= MOD_SHIFT;
        if (hotKey.Modifiers.HasFlag(ModifierKeys.Windows))
            modifiers |= MOD_WIN;

        isRegistered_ = RegisterHotKey(window, Id, modifiers, (uint)KeyInterop.VirtualKeyFromKey(hotKey.Key));
        if (!isRegistered_)
            Problem = $"{hotKey} is used by another application or by Windows, choose another shortcut.";
    }

    public void Unregister()
    {
        if (isRegistered_)
            _ = UnregisterHotKey(window, Id);

        isRegistered_ = false;
    }

    public static bool IsHotKeyMessage(int msg, IntPtr wParam) => msg == WM_HOTKEY && wParam == Id;
}

/// <summary>
/// The text of the clipboard as the text of a search, when the global shortcut brings up the window.
/// </summary>
internal static class ClipboardSearchText
{
    /// <summary>
    /// More is rather a copied file than a searched text.
    /// </summary>
    public const int MaxLength = 200;

    /// <summary>
    /// The first line with text, trimmed and cut to <see cref="MaxLength"/>; escaped for a regular expression search,
    /// so the copied text is found as it is. Null when the clipboard holds no text.
    /// </summary>
    public static string? Prepare(string? clipboard, bool isRegex)
    {
        if (clipboard == null)
            return null;

        string? line = null;
        foreach (var candidate in clipboard.Split('\n'))
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                line = candidate.Trim();
                break;
            }
        }

        if (line == null)
            return null;

        if (line.Length > MaxLength)
            line = line[..MaxLength].TrimEnd();

        return isRegex ? EscapeRegex(line) : line;
    }

    /// <summary>
    /// Escapes the special characters of the Perl regular expressions of git (--perl-regexp).
    /// </summary>
    internal static string EscapeRegex(string text)
    {
        var escaped = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (@"\^$.|?*+()[]{}".Contains(c, StringComparison.Ordinal))
                escaped.Append('\\');
            escaped.Append(c);
        }

        return escaped.ToString();
    }
}
