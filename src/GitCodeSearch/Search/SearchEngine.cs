using GitCodeSearch.Model;
using GitCodeSearch.Search.Provider;
using GitCodeSearch.Search.Result;
using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Search
{
    internal class SearchEngine(string Search, string Author, ObservableCollection<ISearchResult> Results, Action<Repository?> OnRepositorySearch)
    {
        /// <summary>
        /// Adding a result to the grouped list gets slower with every result, so the UI thread is given back after this much work.
        /// </summary>
        private static readonly TimeSpan TimeSlice = TimeSpan.FromMilliseconds(25);

        public SearchType SearchType { get; } = Settings.Current.SearchType;
        public string Pattern { get; } = Settings.Current.Pattern;
        public Branch Branch { get; } = Settings.Current.Branch;
        public bool IsCaseSensitive { get; } = Settings.Current.IsCaseSensitive;
        public bool IsRegex { get; } = Settings.Current.IsRegex;
        public bool IsWholeWord { get; } = Settings.Current.IsWholeWord;

        public async Task SearchAsync(CancellationToken cancellationToken)
        {
            foreach (var repository in Settings.Current.Repositories.OrderByDescending(r => r.IsActiveRepository()))
            {
                OnRepositorySearch.Invoke(repository);

                if (!repository.IsActiveRepository() && !Settings.Current.ShowInactiveRepositoriesInSearchResult)
                {
                    continue;
                }

                ISearchProvider searchProvider = CreateSearchProvider(repository);

                if (repository.IsActiveRepository())
                {
                    await SearchRepositoryInternalAsync(searchProvider, cancellationToken)
                        .ForEachInTimeSlicesAsync(Results.Add, TimeSlice, cancellationToken)
                        .ConfigureAwait(true);
                }
                else
                {
                    var (count, errorResult) = await CountRepositoryResultsAsync(searchProvider, cancellationToken)
                        .ConfigureAwait(true);

                    if (errorResult != null)
                    {
                        Results.Add(errorResult);
                    }
                    else if (count > 0 && !cancellationToken.IsCancellationRequested)
                    {
                        Results.Add(new InactiveRepositorySearchResult(repository, count));
                    }
                }

                if (cancellationToken.IsCancellationRequested)
                    break;
            }

            OnRepositorySearch.Invoke(null);
        }

        public async Task SearchRepositoryAsync(Repository repository, int index, CancellationToken cancellationToken)
        {
            bool first = true;
            ISearchProvider searchProvider = CreateSearchProvider(repository);
            await SearchRepositoryInternalAsync(searchProvider, cancellationToken).ForEachInTimeSlicesAsync(result =>
            {
                if (first)
                {
                    first = false;
                    Results[index] = result;
                }
                else
                {
                    Results.Insert(index, result);
                }

                index++;
            }, TimeSlice, cancellationToken)
                .ConfigureAwait(true);
        }

        private static async IAsyncEnumerable<ISearchResult> SearchRepositoryInternalAsync(ISearchProvider provider, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            string? error = null;

            // as bytes: the lines of git grep are in the encoding of each file
            await foreach (var line in GitProcess.RunByteLinesAsync(provider.Repository, provider.GetArguments(), e => error = e, cancellationToken)
                .ConfigureAwait(false))
            {
                if (provider.TryParseSearchResult(line, out var searchResult))
                    yield return searchResult;
                else if (provider.TryParseErrorResult(System.Text.Encoding.UTF8.GetString(line), out var errorResult))
                    yield return errorResult;
            }

            if (error != null && provider.TryParseErrorResult(error, out var gitErrorResult))
                yield return gitErrorResult;
        }

        private static async Task<(int Count, ISearchResult? ErrorResult)> CountRepositoryResultsAsync(ISearchProvider provider, CancellationToken cancellationToken)
        {
            var (output, error) = await GitProcess.RunWithErrorAsync(provider.Repository, provider.GetCountArguments(), cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            int count = 0;
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (provider.TryParseCount(line.TrimEnd('\r'), out int lineCount))
                    count += lineCount;
            }

            return provider.TryParseErrorResult(error, out var errorResult) ? (count, errorResult) : (count, null);
        }

        private ISearchProvider CreateSearchProvider(Repository repository)
        {
            return SearchType switch
            {
                SearchType.FileContent => new FileContentSearchProvider(CreateSearchQuery<FileContentSearchQuery>(repository)),
                SearchType.CommitMessage => new CommitMessageSearchProvider(CreateSearchQuery<CommitMessageSearchQuery>(repository)),
                SearchType.CodeHistory => new CodeHistorySearchProvider(CreateSearchQuery<CodeHistorySearchQuery>(repository)),
                _ => throw new InvalidOperationException("Invalid search type"),
            };
        }

        private T CreateSearchQuery<T>(Repository repository) where T : SearchQuery
        {
            return SearchType switch
            {
                SearchType.FileContent => (T)(SearchQuery)new FileContentSearchQuery(Search, Pattern, Branch, repository, IsCaseSensitive, IsRegex, IsWholeWord),
                SearchType.CommitMessage => (T)(SearchQuery)new CommitMessageSearchQuery(Search, Author, Branch, repository, IsCaseSensitive, IsRegex),
                SearchType.CodeHistory => (T)(SearchQuery)new CodeHistorySearchQuery(Search, Author, Pattern, Branch, repository, IsCaseSensitive, IsRegex),
                _ => throw new InvalidOperationException("Invalid search type"),
            };
        }
    }
}
