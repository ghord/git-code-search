using GitCodeSearch.Model;
using GitCodeSearch.ViewModels;
using System;

namespace GitCodeSearch.Tests;

/// <summary>
/// The view model reads the static <see cref="Settings.Current"/>, which these tests replace.
/// </summary>
[Collection(nameof(SettingsCollection))]
public sealed class SettingsViewModelTests : IDisposable
{
    private readonly Settings originalSettings_ = Settings.Current;

    public void Dispose() => Settings.Current = originalSettings_;

    private static SettingsViewModel Create(Settings settings)
    {
        Settings.Current = settings;
        return new SettingsViewModel();
    }

    [Fact]
    public void DisabledAutoFetchIsStoredAsZero()
    {
        var viewModel = Create(new Settings { AutoFetchInterval = 10 });

        Assert.True(viewModel.IsAutoFetchEnabled);
        Assert.Equal(10, viewModel.AutoFetchMinutes);

        viewModel.IsAutoFetchEnabled = false;

        Assert.Equal(0, viewModel.AutoFetchInterval);
    }

    [Fact]
    public void EnablingAutoFetchOffersTheDefaultInterval()
    {
        var viewModel = Create(new Settings { AutoFetchInterval = 0 });

        viewModel.IsAutoFetchEnabled = true;

        Assert.Equal(15, viewModel.AutoFetchInterval);
    }

    [Fact]
    public void KeepsAnIntervalOutsideTheOfferedOnes()
    {
        var viewModel = Create(new Settings { AutoFetchInterval = 7 });

        Assert.Contains(7, viewModel.AutoFetchIntervals);
        Assert.Equal(7, viewModel.AutoFetchInterval);
    }

    [Fact]
    public void InvalidBranchRegexDisablesApply()
    {
        var viewModel = Create(new Settings());

        viewModel.InvalidBranchRegex = "(cherry-pick";

        Assert.False(viewModel.CanApply);
        Assert.NotNull(viewModel.InvalidBranchRegexError);

        viewModel.ResetInvalidBranchRegexCommand.Execute(null);

        Assert.True(viewModel.CanApply);
        Assert.Equal(Settings.DefaultInvalidBranchRegex, viewModel.InvalidBranchRegex);
    }

    [Fact]
    public void ActiveHeaderShowsMixedStateAndActivatesAll()
    {
        var viewModel = Create(new Settings());
        viewModel.Repositories.Add(new RepositoryViewModel(@"C:\none\a", active: true));
        viewModel.Repositories.Add(new RepositoryViewModel(@"C:\none\b", active: false));

        Assert.Null(viewModel.AreAllRepositoriesActive);

        // a click on a mixed two-state check box sets it to false, which activates all
        viewModel.AreAllRepositoriesActive = false;
        Assert.True(viewModel.AreAllRepositoriesActive);

        viewModel.AreAllRepositoriesActive = false;
        Assert.False(viewModel.AreAllRepositoriesActive);
    }

    [Fact]
    public void AddsFavouriteOnceAndMovesIt()
    {
        var viewModel = Create(new Settings { FavouriteBranches = [new Branch("main")] });

        viewModel.NewFavourite = " develop ";
        viewModel.AddFavouriteCommand.Execute(null);
        viewModel.NewFavourite = "develop";
        viewModel.AddFavouriteCommand.Execute(null);
        viewModel.MoveFavouriteUpCommand.Execute("develop");

        Assert.Equal(["develop", "main"], viewModel.FavouriteBranches);
        Assert.Equal(string.Empty, viewModel.NewFavourite);
    }

    [Fact]
    public void MarksMissingRepository()
    {
        var repository = new RepositoryViewModel(@"C:\does-not-exist\repo");

        Assert.False(repository.Exists);
        Assert.Equal("repo", repository.Name);
        Assert.NotNull(repository.StatusDescription);
    }

    [Theory]
    [InlineData(0.5, "just now")]
    [InlineData(1, "1 minute ago")]
    [InlineData(90, "1 hour ago")]
    [InlineData(60 * 24 * 3, "3 days ago")]
    [InlineData(60 * 24 * 65, "2 months ago")]
    public void FormatsLastFetchAge(double minutes, string expected)
    {
        Assert.Equal(expected, RepositoryViewModel.FormatRelative(TimeSpan.FromMinutes(minutes)));
    }
}
