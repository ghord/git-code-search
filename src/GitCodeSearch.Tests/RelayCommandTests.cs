using GitCodeSearch.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Tests;

public class RelayCommandTests
{
    [Fact]
    public void ActionWhichDoesNotAwaitIsDoneWhenExecuteReturns()
    {
        int runs = 0;
        var command = new RelayCommand(() => runs++);

        command.Execute(null);

        Assert.Equal(1, runs);
        Assert.False(command.IsRunning);
    }

    [Fact]
    public void ExecuteReturnsWhileTheActionAwaits()
    {
        var done = new TaskCompletionSource();
        var command = new RelayCommand(() => done.Task);

        command.Execute(null);

        Assert.True(command.IsRunning);
        Assert.False(command.CanExecute(null));

        done.SetResult();

        Assert.False(command.IsRunning);
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void CommandEndsWhenItsActionEndsWhileAnotherCommandRuns()
    {
        // a fetch, and a search started while it runs: the fetch ended long before the search,
        // but each run had a message loop of its own, and the fetch waited for the loop of the search to end
        var fetchDone = new TaskCompletionSource();
        var searchDone = new TaskCompletionSource();
        var fetch = new RelayCommand(_ => fetchDone.Task);
        var search = new SelfCancelledCommand(_ => searchDone.Task);

        fetch.Execute(null);
        search.Execute(null);
        fetchDone.SetResult();

        Assert.False(fetch.IsRunning);
        Assert.True(search.IsRunning);

        searchDone.SetResult();

        Assert.False(search.IsRunning);
    }

    [Fact]
    public void NewSearchCancelsTheRunningOneAndRunsUntilItEnds()
    {
        List<CancellationToken> tokens = [];
        List<TaskCompletionSource> runs = [];
        var search = new SelfCancelledCommand(token =>
        {
            tokens.Add(token);
            var run = new TaskCompletionSource();
            token.Register(() => run.TrySetCanceled(token));
            runs.Add(run);
            return run.Task;
        });

        search.Execute(null);
        search.Execute(null);

        Assert.True(tokens[0].IsCancellationRequested);
        Assert.False(tokens[1].IsCancellationRequested);
        // the cancelled first search has ended, the second goes on
        Assert.True(runs[0].Task.IsCanceled);
        Assert.True(search.IsRunning);

        runs[1].SetResult();

        Assert.False(search.IsRunning);
    }

    [Fact]
    public void CancelCommandCancelsTheRunningAction()
    {
        CancellationToken token = default;
        var command = new RelayCommand(t =>
        {
            token = t;
            var run = new TaskCompletionSource();
            t.Register(() => run.TrySetCanceled(t));
            return run.Task;
        });

        command.Execute(null);
        command.CancelCommand!.Execute(null);

        Assert.True(token.IsCancellationRequested);
        Assert.False(command.IsRunning);
    }

    [Fact]
    public void ErrorOfTheActionIsShownNotThrown()
    {
        // shown by the ErrorReporter, which has no window in a test
        var command = new RelayCommand(() => throw new InvalidOperationException("failed"));

        command.Execute(null);

        Assert.False(command.IsRunning);
    }

    [Fact]
    public async Task ErrorReachesACallerWhichWaits()
    {
        var command = new RelayCommand<string>(text => throw new InvalidOperationException(text));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => command.ExecuteAsync("failed"));

        Assert.Equal("failed", error.Message);
        Assert.False(command.IsRunning);
    }

    [Fact]
    public void CommandWithParameterRunsOnlyForItsType()
    {
        List<string> parameters = [];
        var command = new RelayCommand<string>(parameters.Add);

        Assert.False(command.CanExecute(42));
        command.Execute(42);
        command.Execute("a");

        Assert.Equal(["a"], parameters);
    }
}
