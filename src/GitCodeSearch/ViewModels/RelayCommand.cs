using GitCodeSearch.Utilities;
using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace GitCodeSearch.ViewModels;

/// <summary>
/// A command which runs again while it runs: the run before is cancelled, e.g. a new search stops the one before.
/// </summary>
public class SelfCancelledCommand(Func<CancellationToken, Task> action, Func<bool>? canExecute = null)
    : RelayCommand(action, canExecute)
{
    public override bool CanExecute(object? parameter)
    {
        return canExecute_?.Invoke() != false;
    }

    public override void Execute(object? parameter)
    {
        if (IsRunning)
        {
            Cancel();
        }

        base.Execute(parameter);
    }
}

/// <summary>
/// Runs an action, which may be asynchronous: <see cref="Execute"/> returns when it awaits, and the UI goes on meanwhile.
/// An action which does not await is done when <see cref="Execute"/> returns. An error of the action is shown
/// (<see cref="ErrorReporter"/>), a cancelled action is not an error.
/// </summary>
public class RelayCommand : ICommand, INotifyPropertyChanged
{
    private readonly Func<CancellationToken, Task> action_;
    protected readonly Func<bool>? canExecute_;
    private readonly CommandRuns runs_;

    public event PropertyChangedEventHandler? PropertyChanged;

    public RelayCommand(Action action, Func<bool>? canExecute = null)
        : this(_ =>
        {
            action();
            return Task.CompletedTask;
        }, canExecute, cancellable: false)
    {
    }

    public RelayCommand(Action<CancellationToken> action, Func<bool>? canExecute = null)
        : this(token =>
        {
            action(token);
            return token.IsCancellationRequested ? Task.FromCanceled(token) : Task.CompletedTask;
        }, canExecute, cancellable: true)
    {
    }

    public RelayCommand(Func<Task> action, Func<bool>? canExecute = null)
        : this(_ => action(), canExecute, cancellable: false)
    {
    }

    public RelayCommand(Func<CancellationToken, Task> action, Func<bool>? canExecute = null)
        : this(action, canExecute, cancellable: true)
    {
    }

    private RelayCommand(Func<CancellationToken, Task> action, Func<bool>? canExecute, bool cancellable)
    {
        action_ = action;
        canExecute_ = canExecute;
        runs_ = new CommandRuns(() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning))));

        if (cancellable)
            CancelCommand = new RelayCommand(Cancel);
    }

    public void Cancel() => runs_.Cancel();

    public event EventHandler? CanExecuteChanged
    {
        add { CommandManager.RequerySuggested += value; }
        remove { CommandManager.RequerySuggested -= value; }
    }

    /// <summary>
    /// True from the start of a run until the latest run ends.
    /// </summary>
    public bool IsRunning => runs_.IsRunning;

    public virtual bool CanExecute(object? parameter)
    {
        return !IsRunning && canExecute_?.Invoke() != false;
    }

    public ICommand? CancelCommand { get; }

    public virtual void Execute(object? parameter) => ExecuteAsync().Forget();

    /// <summary>
    /// Runs the action like <see cref="Execute"/>, for a caller which waits for its end; its error is thrown, not shown.
    /// </summary>
    public Task ExecuteAsync() => runs_.RunAsync(action_);
}

public class RelayCommand<T> : ICommand, INotifyPropertyChanged
{
    private readonly Func<T, CancellationToken, Task> action_;
    private readonly Func<T, bool>? canExecute_;
    private readonly CommandRuns runs_;

    public event PropertyChangedEventHandler? PropertyChanged;

    public RelayCommand(Action<T> action, Func<T, bool>? canExecute = null)
        : this((param, _) =>
        {
            action(param);
            return Task.CompletedTask;
        }, canExecute, cancellable: false)
    {
    }

    public RelayCommand(Action<CancellationToken> action, Func<T, bool>? canExecute = null)
        : this((param, token) =>
        {
            action(token);
            return token.IsCancellationRequested ? Task.FromCanceled(token) : Task.CompletedTask;
        }, canExecute, cancellable: true)
    {
    }

    public RelayCommand(Func<T, Task> action, Func<T, bool>? canExecute = null)
        : this((param, _) => action(param), canExecute, cancellable: false)
    {
    }

    public RelayCommand(Func<T, CancellationToken, Task> action, Func<T, bool>? canExecute = null)
        : this(action, canExecute, cancellable: true)
    {
    }

    private RelayCommand(Func<T, CancellationToken, Task> action, Func<T, bool>? canExecute, bool cancellable)
    {
        action_ = action;
        canExecute_ = canExecute;
        runs_ = new CommandRuns(() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsRunning))));

        if (cancellable)
            CancelCommand = new RelayCommand(runs_.Cancel);
    }

    public event EventHandler? CanExecuteChanged
    {
        add { CommandManager.RequerySuggested += value; }
        remove { CommandManager.RequerySuggested -= value; }
    }

    /// <summary>
    /// True from the start of a run until the latest run ends.
    /// </summary>
    public bool IsRunning => runs_.IsRunning;

    public bool CanExecute(object? parameter)
    {
        if (parameter is T value)
        {
            return !IsRunning && canExecute_?.Invoke(value) != false;
        }
        else
        {
            return false;
        }
    }

    public ICommand? CancelCommand { get; }

    public void Execute(object? parameter)
    {
        if (parameter is T value)
            ExecuteAsync(value).Forget();
    }

    /// <summary>
    /// Runs the action like <see cref="Execute"/>, for a caller which waits for its end; its error is thrown, not shown.
    /// </summary>
    public Task ExecuteAsync(T parameter) => runs_.RunAsync(token => action_(parameter, token));
}

/// <summary>
/// The runs of a command: each has its own cancellation, and the command runs until the latest run ends.
/// A run which ends after a newer one started (it was cancelled by <see cref="SelfCancelledCommand"/>) changes nothing,
/// and a run of one command never waits for a run of another, as it did when every run had a message loop of its own.
/// </summary>
internal sealed class CommandRuns(Action isRunningChanged)
{
    private CancellationTokenSource? latest_;

    public bool IsRunning { get; private set; }

    /// <summary>
    /// Cancels the latest run; it is the only one which may still run, the ones before were cancelled when it started.
    /// </summary>
    public void Cancel() => latest_?.Cancel();

    public async Task RunAsync(Func<CancellationToken, Task> action)
    {
        // not disposed: Cancel may still be called on a source which already ended
        var run = new CancellationTokenSource();
        latest_ = run;
        SetRunning(true);

        try
        {
            await action(run.Token);
        }
        finally
        {
            if (latest_ == run)
            {
                latest_ = null;
                SetRunning(false);
            }
        }
    }

    private void SetRunning(bool isRunning)
    {
        IsRunning = isRunning;
        isRunningChanged();
        CommandManager.InvalidateRequerySuggested();
    }
}
