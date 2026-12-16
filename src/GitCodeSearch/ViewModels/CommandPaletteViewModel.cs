using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;

namespace GitCodeSearch.ViewModels;

/// <summary>
/// An entry of the command palette: a command of the application with its parameter, e.g. "Branch: origin/main".
/// </summary>
/// <param name="Category">Groups the entries, shown before the title and matched with it.</param>
/// <param name="Shortcut">The key of the command in the main window, empty when it has none.</param>
internal sealed record PaletteCommand(string Category, string Title, ICommand Command, object? Parameter = null, string Shortcut = "")
{
    /// <summary>
    /// What the query is matched against and how the entry is remembered among the recently used ones.
    /// </summary>
    public string Text => $"{Category}: {Title}";

    public bool CanExecute => Command.CanExecute(Parameter);
}

/// <summary>
/// The command palette (Ctrl+Shift+P): every command of the application, found by typing a few letters of its name.
/// </summary>
/// <param name="getCommands">The entries, asked for at each opening: they depend on the state, e.g. the tabs and the branches.</param>
/// <param name="recent">The texts of the recently used entries, the latest first; kept in the settings.</param>
internal sealed class CommandPaletteViewModel(Func<IEnumerable<PaletteCommand>> getCommands, List<string> recent) : ViewModelBase
{
    /// <summary>
    /// More would make the list slow to scroll through, a longer query finds the others.
    /// </summary>
    internal const int MaxShown = 100;

    /// <summary>
    /// How many recently used entries are remembered.
    /// </summary>
    internal const int MaxRecent = 20;

    private List<PaletteCommand> commands_ = [];

    public bool IsOpen
    {
        get;
        set => SetField(ref field, value);
    }

    public string Filter
    {
        get;
        set
        {
            SetField(ref field, value);
            UpdateItems();
        }
    } = string.Empty;

    public ObservableCollection<PaletteCommand> Items { get; } = [];

    public PaletteCommand? SelectedItem
    {
        get;
        set => SetField(ref field, value);
    }

    public void Open()
    {
        commands_ = [.. getCommands()];
        Filter = string.Empty;
        IsOpen = true;
    }

    public void Close() => IsOpen = false;

    /// <summary>
    /// Moves the selection by <paramref name="delta"/> entries, stopping at the first and the last one.
    /// </summary>
    public void MoveSelection(int delta)
    {
        if (Items.Count == 0)
            return;

        int index = SelectedItem == null ? -1 : Items.IndexOf(SelectedItem);
        SelectedItem = Items[Math.Clamp(index + delta, 0, Items.Count - 1)];
    }

    /// <summary>
    /// Runs the entry, or the selected one, after closing the palette: a command may open a dialog or move the focus.
    /// </summary>
    public void Execute(PaletteCommand? command = null)
    {
        command ??= SelectedItem;
        if (command == null || !command.CanExecute)
            return;

        Close();
        Remember(recent, command.Text);
        command.Command.Execute(command.Parameter);
    }

    private void UpdateItems()
    {
        Items.Clear();
        foreach (var command in Rank(commands_, Filter, recent).Take(MaxShown))
            Items.Add(command);

        SelectedItem = Items.FirstOrDefault(c => c.CanExecute) ?? Items.FirstOrDefault();
    }

    /// <summary>
    /// The entries which match the query, the best first. Without a query the recently used ones come first, the others keep their order.
    /// Entries which cannot run now come after the ones which can, so Enter runs one which works.
    /// </summary>
    internal static IEnumerable<PaletteCommand> Rank(IEnumerable<PaletteCommand> commands, string query, IReadOnlyList<string> recent)
    {
        return commands
            .Select((command, index) => (Command: command, Index: index, Score: FuzzyMatcher.Score(query, command.Text)))
            .Where(c => c.Score != null)
            .OrderByDescending(c => c.Command.CanExecute)
            .ThenByDescending(c => c.Score + RecentBonus(recent, c.Command.Text))
            .ThenBy(c => c.Index)
            .Select(c => c.Command);
    }

    /// <summary>
    /// Larger for an entry used more recently, enough to put it first among equal matches but not before a clearly better one.
    /// </summary>
    private static int RecentBonus(IReadOnlyList<string> recent, string text)
    {
        for (int i = 0; i < recent.Count; i++)
        {
            if (string.Equals(recent[i], text, StringComparison.Ordinal))
                return MaxRecent - i;
        }

        return 0;
    }

    internal static void Remember(List<string> recent, string text)
    {
        recent.RemoveAll(r => string.Equals(r, text, StringComparison.Ordinal));
        recent.Insert(0, text);
        if (recent.Count > MaxRecent)
            recent.RemoveRange(MaxRecent, recent.Count - MaxRecent);
    }
}
