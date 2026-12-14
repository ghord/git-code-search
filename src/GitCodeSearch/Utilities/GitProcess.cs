using GitCodeSearch.Model;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GitCodeSearch.Utilities;

/// <summary>
/// Runs git in a repository. Both output streams are always read while git runs:
/// a stream nobody reads fills its pipe buffer (a few kB) and git then waits forever.
/// </summary>
public static class GitProcess
{
    /// <summary>
    /// Returns the output lines of git. Its error output is not a line: when git fails, it goes to <paramref name="onError"/>.
    /// </summary>
    public static async IAsyncEnumerable<string> RunLinesAsync(Repository repository, IEnumerable<string> arguments,
        [EnumeratorCancellation] CancellationToken cancellationToken = default, Action<string>? onError = null)
    {
        using var process = StartProcess(repository, arguments);

        if (process == null)
            yield break;

        using var registration = KillOnCancel(process, cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(CancellationToken.None);

        try
        {
            var reader = process.StandardOutput;

            while (await reader.ReadLineAsync(cancellationToken) is string line)
            {
                if (cancellationToken.IsCancellationRequested)
                    yield break;

                yield return line;
            }

            await process.WaitForExitAsync(cancellationToken);
            string error = await errorTask;

            if (process.ExitCode != 0 && !string.IsNullOrWhiteSpace(error))
                onError?.Invoke(error);
        }
        finally
        {
            // the caller may stop before the end of the output
            Kill(process);
            await ObserveAsync(errorTask);
        }
    }

    public static async Task<string> RunAsync(Repository repository, IEnumerable<string> arguments, CancellationToken cancellationToken = default)
    {
        return (await RunWithErrorAsync(repository, arguments, cancellationToken)).Output;
    }

    /// <summary>
    /// Runs git and returns its output and, if it failed, its error output.
    /// </summary>
    public static async Task<(string Output, string Error)> RunWithErrorAsync(Repository repository, IEnumerable<string> arguments, CancellationToken cancellationToken = default)
    {
        using var process = StartProcess(repository, arguments);

        if (process == null)
            return (string.Empty, string.Empty);

        using var registration = KillOnCancel(process, cancellationToken);
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await Task.WhenAll(outputTask, errorTask);
            await process.WaitForExitAsync(cancellationToken);
        }
        finally
        {
            Kill(process);
        }

        return (outputTask.Result, process.ExitCode != 0 ? errorTask.Result : string.Empty);
    }

    /// <summary>
    /// Runs git for its effect; returns its error output if it failed.
    /// </summary>
    public static async Task<string> RunVoidAsync(Repository repository, IEnumerable<string> arguments, CancellationToken cancellationToken = default)
    {
        return (await RunWithErrorAsync(repository, arguments, cancellationToken)).Error;
    }

    private static Process? StartProcess(Repository repository, IEnumerable<string> arguments)
    {
        // by default git writes a path with non-ASCII characters quoted and octal-escaped ("za\305\274..."), which no file has
        var psi = new ProcessStartInfo("git", ["-c", "core.quotePath=false", .. arguments])
        {
            WorkingDirectory = repository.Path,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        return Process.Start(psi);
    }

    private static CancellationTokenRegistration KillOnCancel(Process process, CancellationToken cancellationToken) =>
        cancellationToken.Register(() => Kill(process));

    /// <summary>
    /// Ends git and the processes it started, e.g. the remote helper of a fetch.
    /// </summary>
    private static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to kill git process: {ex.Message}");
        }
    }

    private static async Task ObserveAsync(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Reading the error output of git failed: {ex.Message}");
        }
    }
}
