using GitCodeSearch.Model;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.ViewModels;

public class RepositoryViewModel : ViewModelBase
{
    public RepositoryViewModel(string path, bool active = false)
    {
        Path = path;
        Active = active;
    }

    public RepositoryViewModel(Repository repository)
    {
        Active = repository.Active;
        Path = repository.Path;
        Status = repository.Status;
    }

    public bool Active
    {
        get => field;
        set => SetField(ref field, value);
    }

    public string Path
    {
        get => field;
        set => SetField(ref field, value);
    }

    public RepositoryStatus? Status
    {
        get => field;
        set => SetField(ref field, value);
    }

    /// <summary>
    /// Unlike the status bar, the settings query inactive repositories too.
    /// </summary>
    public async Task<RepositoryStatus?> GetStatusAsync(CancellationToken token)
    {
        return IsRepository() ? await RepositoryStatusViewModel.GetStatusAsync(new Repository(Path, Active), token) : null;
    }

    public async Task FetchAsync(CancellationToken token)
    {
        if (IsRepository())
            await new Repository(Path, Active).FetchAsync(token);
    }

    private bool IsRepository() => !string.IsNullOrEmpty(Path) && Directory.Exists(System.IO.Path.Combine(Path, ".git"));
}

public class RepositoriesViewModel : ObservableCollection<RepositoryViewModel>
{
    public RepositoriesViewModel(List<Repository> repositories)
    {
        foreach(var repository in repositories)
        {
            Add(new RepositoryViewModel(repository));
        }
    }

    public static implicit operator Repositories(RepositoriesViewModel viewModel)
    {
        var repositories = new Repositories();
        foreach (var repository in viewModel)
        {
            repositories.Add(new Repository(repository.Path, repository.Active));
        }
        return repositories;
    }
}
