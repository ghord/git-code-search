using System.Threading;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Requests of which only the latest counts, e.g. loading the preview of the selected result while the selection moves on:
/// starting a request cancels the one before, so it does not run git or read a file for a result nobody looks at any more.
/// Used on the UI thread only.
/// </summary>
internal sealed class LatestRequest
{
    private CancellationTokenSource? current_;

    /// <summary>
    /// Cancels the previous request and returns the token of the new one, cancelled also with <paramref name="cancellationToken"/>:
    /// a request whose token is not cancelled is the latest.
    /// </summary>
    public CancellationToken Start(CancellationToken cancellationToken = default)
    {
        var previous = current_;
        current_ = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // not disposed: the cancelled request may still register on its token while it ends
        previous?.Cancel();

        return current_.Token;
    }
}
