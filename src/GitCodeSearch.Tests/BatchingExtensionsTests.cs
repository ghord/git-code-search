using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace GitCodeSearch.Tests;

public class BatchingExtensionsTests
{
    private static readonly TimeSpan TimeSlice = TimeSpan.FromMilliseconds(10);

    private static async IAsyncEnumerable<int> Range(int count, TimeSpan delay = default, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        for (int i = 0; i < count; i++)
        {
            if (delay > TimeSpan.Zero)
                await Task.Delay(delay, cancellationToken);
            else
                await Task.Yield();

            cancellationToken.ThrowIfCancellationRequested();
            yield return i;
        }
    }

    [Fact]
    public async Task PassesAllItemsInOrder()
    {
        List<int> items = [];

        await Range(5000).ForEachInTimeSlicesAsync(items.Add, TimeSpan.Zero);

        Assert.Equal(Enumerable.Range(0, 5000), items);
    }

    [Fact]
    public async Task EmptySourcePassesNoItem()
    {
        int items = 0;

        await Range(0).ForEachInTimeSlicesAsync(_ => items++, TimeSlice);

        Assert.Equal(0, items);
    }

    [Fact]
    public async Task PropagatesSourceException()
    {
        static async IAsyncEnumerable<int> Failing()
        {
            yield return 1;
            await Task.Yield();
            throw new InvalidOperationException("source failed");
        }

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => Failing().ForEachInTimeSlicesAsync(_ => { }, TimeSlice));

        Assert.Equal("source failed", exception.Message);
    }

    [Fact]
    public async Task CancellationStopsItemsAndThrows()
    {
        using var cts = new CancellationTokenSource();
        int items = 0;

        var task = Range(int.MaxValue, TimeSpan.FromMilliseconds(1)).ForEachInTimeSlicesAsync(_ =>
        {
            if (++items == 10)
                cts.Cancel();
        }, TimeSlice, cts.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);

        await Task.Delay(TimeSlice * 3);
        Assert.Equal(10, items);
    }

    /// <summary>
    /// Input is dispatched below the priority of the awaited continuations, so it runs only if the items yield explicitly.
    /// </summary>
    [Fact]
    public void SlowItemsLetInputRunOnDispatcher()
    {
        const int Count = 50;
        int itemsWhenInputRan = -1;
        ExceptionDispatchInfo? failure = null;

        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));

            dispatcher.BeginInvoke(new Func<Task>(async () =>
            {
                int items = 0;
                try
                {
                    await Range(Count).ForEachInTimeSlicesAsync(_ =>
                    {
                        Thread.Sleep(5);
                        if (++items == 1)
                            dispatcher.BeginInvoke(DispatcherPriority.Input, () => itemsWhenInputRan = items);
                    }, TimeSlice);
                }
                catch (Exception e)
                {
                    failure = ExceptionDispatchInfo.Capture(e);
                }
                finally
                {
                    dispatcher.InvokeShutdown();
                }
            }));

            Dispatcher.Run();
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));

        failure?.Throw();
        Assert.InRange(itemsWhenInputRan, 1, Count - 1);
    }
}
