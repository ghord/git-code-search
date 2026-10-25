using GitCodeSearch.Utilities;
using System.Threading.Tasks;

namespace GitCodeSearch.Model;

public record RepositoryBranch(Repository Repository, Branch Branch)
{
    private const string DefaultRemote = "origin";

    public async Task<string> GetRemoteUrlAsync()
    {
        return await GetRemoteUrlAsync(await ResolveRemoteBranchAsync());
    }

    public async Task<string> GetRemoteUrlAsync(Branch remoteBranch)
    {
        string repositoryUrl = (await GitProcess.RunAsync(Repository, ["remote", "get-url", remoteBranch.Remote])).Trim();

        return repositoryUrl.EndsWith(".git") ? repositoryUrl[..^4] : repositoryUrl;
    }

    public async Task<Branch> ResolveRemoteBranchAsync()
    {
        if (!string.IsNullOrEmpty(Branch.Remote))
        {
            return Branch;
        }

        string localBranch = Branch == Branch.Empty
            ? (await GitProcess.RunAsync(Repository, ["rev-parse", "--abbrev-ref", "HEAD"])).Trim()
            : Branch.Name;

        string upstream = (await GitProcess.RunAsync(Repository, ["rev-parse", "--abbrev-ref", "--symbolic-full-name", $"{localBranch}@{{u}}"])).Trim();

        return new Branch(string.IsNullOrEmpty(upstream) ? $"{DefaultRemote}/{localBranch}" : upstream);
    }
}
