using GitCodeSearch.Converters;
using System;
using System.Text.Json.Serialization;

namespace GitCodeSearch.Model;

[JsonConverter(typeof(BranchConverter))]
internal class Branch(string branch)
{
    public static readonly Branch Empty = new(string.Empty);

    public bool IsFavourite { get; set; }

    public string Name { get; } = GetBranch(branch);
    public string Remote { get; } = GetRemote(branch);

    public override string ToString() => string.IsNullOrEmpty(branch) ? "(local)" : branch;

    public static implicit operator string(Branch branch) => branch.ToString();

    private static string GetRemote(string branch)
    {
        int separator = branch.IndexOf('/', StringComparison.Ordinal);
        return separator > 0 ? branch[..separator] : string.Empty;
    }

    private static string GetBranch(string branch)
    {
        int separator = branch.IndexOf('/', StringComparison.Ordinal);
        return separator > 0 ? branch[(separator + 1)..] : branch;
    }
}
