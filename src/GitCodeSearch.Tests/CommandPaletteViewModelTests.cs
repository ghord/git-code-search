using GitCodeSearch.ViewModels;
using System.Collections.Generic;
using System.Linq;

namespace GitCodeSearch.Tests;

public class CommandPaletteViewModelTests
{
    private static PaletteCommand Entry(string category, string title, bool canExecute = true, System.Action? action = null) =>
        new(category, title, new RelayCommand(action ?? (() => { }), () => canExecute));

    private static readonly PaletteCommand[] Commands =
    [
        Entry("Search", "Search"),
        Entry("View", "Toggle preview"),
        Entry("Results", "Save results"),
        Entry("Repositories", "Fetch all"),
    ];

    [Fact]
    public void WithoutQueryKeepsTheOrderAfterTheRecentlyUsed()
    {
        var ranked = CommandPaletteViewModel.Rank(Commands, "", ["Repositories: Fetch all"]).Select(c => c.Title);

        Assert.Equal(["Fetch all", "Search", "Toggle preview", "Save results"], ranked);
    }

    [Fact]
    public void FiltersAndSortsByTheMatch()
    {
        var ranked = CommandPaletteViewModel.Rank(Commands, "save", []).Select(c => c.Title);

        Assert.Equal(["Save results"], ranked);
    }

    [Fact]
    public void PutsCommandsWhichCannotRunLast()
    {
        PaletteCommand[] commands = [Entry("Results", "Save results", canExecute: false), Entry("Results", "Search results")];

        var ranked = CommandPaletteViewModel.Rank(commands, "s r", []).Select(c => c.Title);

        Assert.Equal(["Search results", "Save results"], ranked);
    }

    [Fact]
    public void RunsTheSelectedCommandClosesAndRemembersIt()
    {
        int runs = 0;
        List<string> recent = ["View: Toggle preview"];
        var palette = new CommandPaletteViewModel(() => [Entry("View", "Toggle preview"), Entry("Repositories", "Fetch all", action: () => runs++)], recent);

        palette.Open();
        palette.Filter = "fetch";
        palette.Execute();

        Assert.Equal(1, runs);
        Assert.False(palette.IsOpen);
        Assert.Equal(["Repositories: Fetch all", "View: Toggle preview"], recent);
    }

    [Fact]
    public void DoesNotRunACommandWhichCannotRun()
    {
        int runs = 0;
        var palette = new CommandPaletteViewModel(() => [new PaletteCommand("Results", "Save results", new RelayCommand(() => runs++, () => false))], []);

        palette.Open();
        palette.Execute();

        Assert.Equal(0, runs);
        Assert.True(palette.IsOpen);
    }

    [Fact]
    public void MovesTheSelectionWithinTheList()
    {
        var palette = new CommandPaletteViewModel(() => Commands, []);
        palette.Open();

        palette.MoveSelection(-1);
        Assert.Equal("Search", palette.SelectedItem?.Title);

        palette.MoveSelection(10);
        Assert.Equal("Fetch all", palette.SelectedItem?.Title);
    }

    [Fact]
    public void KeepsALimitedNumberOfRecentCommands()
    {
        List<string> recent = [];
        for (int i = 0; i < CommandPaletteViewModel.MaxRecent + 5; i++)
            CommandPaletteViewModel.Remember(recent, $"Entry {i}");

        CommandPaletteViewModel.Remember(recent, "Entry 10");

        Assert.Equal(CommandPaletteViewModel.MaxRecent, recent.Count);
        Assert.Equal("Entry 10", recent[0]);
        Assert.Equal(1, recent.Count(r => r == "Entry 10"));
    }
}
