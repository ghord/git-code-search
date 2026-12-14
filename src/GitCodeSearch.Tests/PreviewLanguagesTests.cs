using GitCodeSearch.Utilities;
using System;
using System.IO;
using System.Linq;

namespace GitCodeSearch.Tests;

public class PreviewLanguagesTests
{
    [Theory]
    [InlineData(@"C:\repo\src\Program.cs", "csharp")]
    [InlineData(@"C:\repo\src\PROGRAM.CS", "csharp")]
    [InlineData(@"C:\repo\src\App.xaml", "xml")]
    [InlineData(@"C:\repo\web\App.tsx", "typescript")]
    [InlineData(@"C:\repo\native\main.c", "cpp")]
    [InlineData(@"C:\repo\tools\main.go", "go")]
    [InlineData(@"C:\repo\tools\lib.rs", "rust")]
    [InlineData(@"C:\repo\Directory.Build.props", "xml")]
    [InlineData(@"C:\repo\Dockerfile", "dockerfile")]
    [InlineData(@"C:\repo\Dockerfile.build", "dockerfile")]
    [InlineData(@"C:\repo\.editorconfig", "ini")]
    [InlineData("src/a.cs", "csharp")]
    [InlineData(@"C:\repo\LICENSE", "plaintext")]
    [InlineData(@"C:\repo\data.bin", "plaintext")]
    public void ChoosesTheLanguageByFileName(string path, string language)
    {
        Assert.Equal(language, PreviewLanguages.FromFileName(path));
    }

    [Fact]
    public void EveryLanguageIsOneOfMonaco()
    {
        // basic-languages has a folder per language, language the few with more than coloring
        string monaco = Path.Combine(AppContext.BaseDirectory, "Monaco", "min", "vs");
        var languages = Directory.GetDirectories(Path.Combine(monaco, "basic-languages"))
            .Concat(Directory.GetDirectories(Path.Combine(monaco, "language")))
            .Select(Path.GetFileName)
            .ToHashSet();

        Assert.All(PreviewLanguages.All.Distinct(), language => Assert.Contains(language, languages));
    }
}
