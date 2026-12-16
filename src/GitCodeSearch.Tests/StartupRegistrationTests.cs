using GitCodeSearch.Utilities;

namespace GitCodeSearch.Tests;

public class StartupRegistrationTests
{
    [Fact]
    public void QuotesThePathAndStartsInTheBackground()
    {
        Assert.Equal(@"""C:\Program Files\Git Code Search\GitCodeSearch.exe"" --background",
            StartupRegistration.CommandLine(@"C:\Program Files\Git Code Search\GitCodeSearch.exe"));
    }
}
