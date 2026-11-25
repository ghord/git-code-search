// Purpose: measure how long adding search results to the grouped results view takes on the UI thread.
// Request: "Niestety paczkowanie wyników zawiesza program" (search "Thi" in e:\projects\business-process-manager hangs).
// Reads real git grep output of the repository, parses it with FileContentSearchProvider and adds the results
// to an ObservableCollection whose default view is grouped like in SearchViewModel.
// Usage: GroupingBenchmark <count> [grouped|flat] [ordered]  - adds in blocks of 1000 and prints the block times
//        GroupingBenchmark <count> slices <seconds>          - adds with ForEachInTimeSlicesAsync on a dispatcher for <seconds>
//                                                               and prints how long an Input priority timer waited at most
using GitCodeSearch.Model;
using GitCodeSearch.Search;
using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using GitCodeSearch.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Threading;

const string RepositoryPath = @"e:\projects\business-process-manager";
int limit = args.Length > 0 ? int.Parse(args[0]) : 20_000;
string mode = args.Length > 1 ? args[1] : "grouped";
bool grouped = mode != "flat";
bool inGroupOrder = args.Length > 2 && args[2] == "ordered";

var thread = new Thread(() =>
{
    var repository = new Repository(RepositoryPath, true);
    var provider = new FileContentSearchProvider(new FileContentSearchQuery("Thi", "*", Branch.Empty, repository, false, false));

    List<ISearchResult> parsed = [];
    foreach (var line in GitProcess.RunLinesAsync(repository, provider.GetArguments()).ToBlockingEnumerable())
    {
        if (provider.TryParseSearchResult(line, out var result))
            parsed.Add(result);
        if (parsed.Count >= limit)
            break;
    }

    var results = new ObservableCollection<ISearchResult>();
    var view = CollectionViewSource.GetDefaultView(results);
    if (grouped)
    {
        view.GroupDescriptions.Add(new RepositoryGroupDescription());
        view.GroupDescriptions.Add(new FileGroupDescription());
        ((ListCollectionView)view).IsDataInGroupOrder = inGroupOrder;
    }

    if (mode == "slices")
    {
        MeasureTimeSlices(parsed, results, TimeSpan.FromSeconds(args.Length > 2 ? int.Parse(args[2]) : 30));
        return;
    }

    var total = Stopwatch.StartNew();
    for (int start = 0; start < parsed.Count; start += 1000)
    {
        var batch = Stopwatch.StartNew();
        foreach (var result in parsed.Skip(start).Take(1000))
            results.Add(result);
        Console.WriteLine($"items {start + 1000,7}  batch {batch.ElapsedMilliseconds,6} ms");
    }
    Console.WriteLine($"{(grouped ? "grouped" : "flat")}{(inGroupOrder ? " (in group order)" : "")}: {parsed.Count} items, total {total.ElapsedMilliseconds} ms");
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();

static void MeasureTimeSlices(List<ISearchResult> parsed, ObservableCollection<ISearchResult> results, TimeSpan duration)
{
    const int ProbeIntervalMs = 50;
    var dispatcher = Dispatcher.CurrentDispatcher;
    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));

    var sinceTick = Stopwatch.StartNew();
    long maxWait = 0;
    var probe = new DispatcherTimer(TimeSpan.FromMilliseconds(ProbeIntervalMs), DispatcherPriority.Input, (_, _) =>
    {
        maxWait = Math.Max(maxWait, sinceTick.ElapsedMilliseconds - ProbeIntervalMs);
        sinceTick.Restart();
    }, dispatcher);

    using var cts = new CancellationTokenSource(duration);
    var total = Stopwatch.StartNew();

    dispatcher.BeginInvoke(new Func<Task>(async () =>
    {
        try
        {
            await parsed.ToAsyncEnumerable().ForEachInTimeSlicesAsync(results.Add, TimeSpan.FromMilliseconds(25), cts.Token);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            probe.Stop();
            Console.WriteLine($"time slices: {results.Count} of {parsed.Count} items in {total.ElapsedMilliseconds} ms, input waited at most {maxWait} ms");
            dispatcher.InvokeShutdown();
        }
    }));

    Dispatcher.Run();
}
