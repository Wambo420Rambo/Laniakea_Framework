using System.Text.RegularExpressions;

namespace Laniakea.Tests;

/// <summary>
/// A comment in the library says why the code is the way it is. Review tags, dates and
/// who decided belong in the commit and the CHANGELOG, where they stay true.
/// </summary>
public sealed partial class CommentRulesTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

    [GeneratedRegex(@"\((?:F|N)\d{1,2}\)|,\s(?:F|N)\d{1,2}\)")]
    private static partial Regex ReviewTag();

    [GeneratedRegex(@"\b20\d\d-\d\d-\d\d\b|owner decision", RegexOptions.IgnoreCase)]
    private static partial Regex DateOrDecision();

    [Fact]
    public void Library_comments_carry_no_review_tags_or_dates()
    {
        var found = new List<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var at = lines[i].IndexOf("//", StringComparison.Ordinal);
                if (at < 0) continue;
                var comment = lines[i][at..];
                if (ReviewTag().IsMatch(comment) || DateOrDecision().IsMatch(comment))
                    found.Add($"{Path.GetRelativePath(Root, file)}:{i + 1}: {comment.Trim()}");
            }
        }

        Assert.True(found.Count == 0, "Say why in the comment instead:\n" + string.Join("\n", found));
    }
}
