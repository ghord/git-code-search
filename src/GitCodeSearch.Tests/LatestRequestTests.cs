using GitCodeSearch.Utilities;
using System.Threading;

namespace GitCodeSearch.Tests;

public class LatestRequestTests
{
    [Fact]
    public void NewRequestCancelsThePreviousOne()
    {
        var requests = new LatestRequest();

        var first = requests.Start();
        var second = requests.Start();

        Assert.True(first.IsCancellationRequested);
        Assert.False(requests.IsLatest(first));
        Assert.False(second.IsCancellationRequested);
        Assert.True(requests.IsLatest(second));
    }

    [Fact]
    public void RequestIsCancelledWithTheGivenToken()
    {
        var requests = new LatestRequest();
        using var cts = new CancellationTokenSource();

        var request = requests.Start(cts.Token);
        cts.Cancel();

        Assert.True(request.IsCancellationRequested);
    }

    [Fact]
    public void CancelledRequestCanStillRegisterWhileItEnds()
    {
        // e.g. git started for the request just before it was cancelled
        var requests = new LatestRequest();
        var first = requests.Start();
        requests.Start();

        bool called = false;
        using var registration = first.Register(() => called = true);

        Assert.True(called);
    }
}
