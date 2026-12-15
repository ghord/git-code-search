using GitCodeSearch.Utilities;
using System.Diagnostics;

namespace GitCodeSearch.Tests;

public class ExplorerHelperTests
{
    /// <summary>
    /// Runs cmd as "Open in Cursor" does, with echo in place of cursor, and returns what it printed.
    /// </summary>
    private static string RunCmd(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        })!;

        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return output.Trim();
    }

    [Theory]
    [InlineData(@"C:\repos\R&D")]
    [InlineData(@"C:\repos\a|b")]
    [InlineData(@"C:\repos\a^b(c)")]
    [InlineData(@"C:\repos\with space&echo injected")]
    public void FolderReachesTheCommandAsOneArgument(string folder)
    {
        string? arguments = ExplorerHelper.GetCmdArguments("echo", folder);

        Assert.NotNull(arguments);
        Assert.Equal($"\"{folder}\"", RunCmd(arguments));
    }

    [Theory]
    [InlineData(@"C:\repos\%PATH%")]
    [InlineData("C:\\repos\\a\"&echo injected")]
    public void FolderCmdWouldChangeIsNotPassed(string folder)
    {
        Assert.Null(ExplorerHelper.GetCmdArguments("echo", folder));
    }
}
