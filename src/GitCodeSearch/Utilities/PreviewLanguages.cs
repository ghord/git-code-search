using System;
using System.Collections.Generic;
using System.IO;

namespace GitCodeSearch.Utilities;

/// <summary>
/// The Monaco language which colors a file in the preview, chosen by its name.
/// Only languages of the Monaco in the Monaco folder: basic-languages, and css, html, json and typescript in language.
/// </summary>
internal static class PreviewLanguages
{
    public const string PlainText = "plaintext";

    private static readonly Dictionary<string, string> ByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        // .NET
        [".cs"] = "csharp", [".csx"] = "csharp", [".cake"] = "csharp",
        [".vb"] = "vb",
        [".fs"] = "fsharp", [".fsi"] = "fsharp", [".fsx"] = "fsharp",
        [".cshtml"] = "razor", [".razor"] = "razor",
        [".xaml"] = "xml", [".axaml"] = "xml",
        [".csproj"] = "xml", [".vbproj"] = "xml", [".fsproj"] = "xml", [".vcxproj"] = "xml", [".dcproj"] = "xml", [".sqlproj"] = "xml",
        [".props"] = "xml", [".targets"] = "xml", [".nuspec"] = "xml", [".resx"] = "xml", [".config"] = "xml", [".manifest"] = "xml",
        [".build"] = "xml", [".include"] = "xml", [".ism"] = "xml", [".wxs"] = "xml", [".wxi"] = "xml", [".ruleset"] = "xml",
        [".xml"] = "xml", [".xsl"] = "xml", [".xslt"] = "xml", [".xsd"] = "xml", [".wsdl"] = "xml", [".svg"] = "xml", [".plist"] = "xml",

        // web
        [".js"] = "javascript", [".mjs"] = "javascript", [".cjs"] = "javascript", [".jsx"] = "javascript",
        [".ts"] = "typescript", [".mts"] = "typescript", [".cts"] = "typescript", [".tsx"] = "typescript",
        [".html"] = "html", [".htm"] = "html",
        [".css"] = "css", [".scss"] = "scss", [".less"] = "less",
        [".json"] = "json", [".jsonc"] = "json", [".json5"] = "json",
        [".graphql"] = "graphql", [".gql"] = "graphql",
        [".hbs"] = "handlebars", [".handlebars"] = "handlebars",
        [".php"] = "php", [".pug"] = "pug", [".twig"] = "twig", [".liquid"] = "liquid",

        // C family and other compiled languages
        [".c"] = "cpp", [".h"] = "cpp", [".cpp"] = "cpp", [".cc"] = "cpp", [".cxx"] = "cpp", [".hpp"] = "cpp", [".hh"] = "cpp", [".hxx"] = "cpp",
        [".inl"] = "cpp", [".ipp"] = "cpp",
        [".m"] = "objective-c", [".mm"] = "objective-c",
        [".java"] = "java", [".kt"] = "kotlin", [".kts"] = "kotlin", [".scala"] = "scala", [".groovy"] = "java", [".gradle"] = "java",
        [".go"] = "go", [".rs"] = "rust", [".swift"] = "swift", [".dart"] = "dart",
        [".pas"] = "pascal", [".dpr"] = "pascal",
        [".sol"] = "solidity", [".proto"] = "protobuf",
        [".sv"] = "systemverilog", [".svh"] = "systemverilog", [".v"] = "systemverilog",

        // scripts
        [".py"] = "python", [".pyw"] = "python", [".pyi"] = "python",
        [".rb"] = "ruby", [".pl"] = "perl", [".pm"] = "perl", [".lua"] = "lua", [".r"] = "r", [".jl"] = "julia", [".tcl"] = "tcl",
        [".ex"] = "elixir", [".exs"] = "elixir", [".clj"] = "clojure", [".cljs"] = "clojure", [".coffee"] = "coffee", [".scm"] = "scheme",
        [".ps1"] = "powershell", [".psm1"] = "powershell", [".psd1"] = "powershell",
        [".bat"] = "bat", [".cmd"] = "bat",
        [".sh"] = "shell", [".bash"] = "shell", [".zsh"] = "shell",

        // data, configuration and documents
        [".sql"] = "sql",
        [".yml"] = "yaml", [".yaml"] = "yaml",
        [".ini"] = "ini", [".cfg"] = "ini", [".editorconfig"] = "ini", [".gitconfig"] = "ini", [".properties"] = "ini", [".toml"] = "ini",
        [".md"] = "markdown", [".markdown"] = "markdown", [".mdx"] = "mdx", [".rst"] = "restructuredtext",
        [".tf"] = "hcl", [".hcl"] = "hcl", [".bicep"] = "bicep",
        [".dockerfile"] = "dockerfile",
    };

    /// <summary>
    /// Files known by their whole name, e.g. a Dockerfile, which has no extension.
    /// </summary>
    private static readonly Dictionary<string, string> ByFileName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Dockerfile"] = "dockerfile",
        ["Containerfile"] = "dockerfile",
        ["Jenkinsfile"] = "java",
        ["Gemfile"] = "ruby",
        ["Rakefile"] = "ruby",
    };

    /// <summary>
    /// Every language a file can get, each must be one of Monaco.
    /// </summary>
    internal static IEnumerable<string> All => [.. ByExtension.Values, .. ByFileName.Values];

    /// <summary>
    /// The language of the file, <see cref="PlainText"/> for a file of no known type.
    /// </summary>
    public static string FromFileName(string path)
    {
        string fileName = Path.GetFileName(path);

        if (ByFileName.TryGetValue(fileName, out string? language))
            return language;

        // e.g. "Dockerfile.build"
        if (fileName.StartsWith("Dockerfile.", StringComparison.OrdinalIgnoreCase))
            return "dockerfile";

        return ByExtension.TryGetValue(Path.GetExtension(fileName), out language) ? language : PlainText;
    }
}
