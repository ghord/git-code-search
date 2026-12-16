using GitCodeSearch.Utilities;
using System.Threading.Tasks;

namespace GitCodeSearch.Model;

internal record RepositoryBranch(Repository Repository, Branch Branch)
{
    private const string DefaultRemote = "origin";

    /// <summary>
    /// The web page of the remote of the branch, null when the remote has none (e.g. a local path) or there is no remote.
    /// </summary>
    public async Task<RemoteRepository?> GetRemoteRepositoryAsync()
    {
        return await GetRemoteRepositoryAsync(await ResolveRemoteBranchAsync().ConfigureAwait(false))
            .ConfigureAwait(false);
    }

    public async Task<RemoteRepository?> GetRemoteRepositoryAsync(Branch remoteBranch)
    {
        return RemoteRepository.FromRemoteUrl(await GitProcess.RunAsync(Repository, ["remote", "get-url", remoteBranch.Remote])
            .ConfigureAwait(false));
    }

    public async Task<Branch> ResolveRemoteBranchAsync()
    {
        if (!string.IsNullOrEmpty(Branch.Remote))
        {
            return Branch;
        }

        string localBranch = Branch == Branch.Empty
            ? (await GitProcess.RunAsync(Repository, ["rev-parse", "--abbrev-ref", "HEAD"]).ConfigureAwait(false)).Trim()
            : Branch.Name;

        string upstream = (await GitProcess.RunAsync(Repository, ["rev-parse", "--abbrev-ref", "--symbolic-full-name", $"{localBranch}@{{u}}"]).ConfigureAwait(false)).Trim();

        return new Branch(string.IsNullOrEmpty(upstream) ? $"{DefaultRemote}/{localBranch}" : upstream);
    }
}
