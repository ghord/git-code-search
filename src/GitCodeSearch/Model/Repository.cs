using GitCodeSearch.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Model;

public class Repository(string path, bool active) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public bool Active { get; set; } = active;

    public string Path { get; set; } = path;

    [JsonIgnore]
    public string Name { get; } = System.IO.Path.GetFileName(path);

    [JsonIgnore]
    public RepositoryStatus? Status
    {
        get => field;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
        }
    }

    public bool IsActiveRepository()
    {
        if (!Active)
            return false;
        if (string.IsNullOrEmpty(Path))
            return false;
        if (!Directory.Exists(Path))
            return false;
        if (!Directory.Exists(System.IO.Path.Combine(Path, ".git")))
            return false;
        return true;
    }

    /// <param name="interactive">When false, git fails instead of asking for credentials.</param>
    /// <returns>The error output of git, empty when the fetch succeeded.</returns>
    public async Task<string> FetchAsync(CancellationToken token, bool interactive = true)
    {
        string[] arguments = interactive
            ? ["fetch", "--all"]
            : ["-c", "credential.interactive=never", "fetch", "--all"];

        return await GitProcess.RunVoidAsync(this, arguments, token);
    }

    public async Task<RepositoryStatus?> GetStatusAsync(CancellationToken token)
    {
        List<string> lines = [];
        await foreach (string line in GitProcess.RunLinesAsync(this, ["--no-optional-locks", "status", "--porcelain=v2", "--branch"], token))
        {
            lines.Add(line);
        }

        string fetchHead = System.IO.Path.Combine(Path, ".git", "FETCH_HEAD");
        DateTime? lastFetch = File.Exists(fetchHead) ? File.GetLastWriteTime(fetchHead) : null;

        return RepositoryStatus.Parse(lines, lastFetch);
    }

    public async IAsyncEnumerable<string> GetBranchesAsync()
    {
        await foreach (string line in GitProcess.RunLinesAsync(this, ["branch", "-r"]))
        {
            if (line.Contains(" -> "))
                continue;

            yield return line.Trim();
        }
    }
}
