namespace Laniakea.Tests;

/// <summary>Every project in the repository is in Laniakea.slnx, so the build and release.ps1 check it too.</summary>
public class SolutionTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

    [Fact]
    public void Every_sample_project_is_in_the_solution()
    {
        var solution = File.ReadAllText(Path.Combine(Root, "Laniakea.slnx")).Replace('\\', '/');
        var missing = Directory.GetFiles(Path.Combine(Root, "samples"), "*.csproj", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Where(path => !path.Split('/').Any(part => part is "bin" or "obj"))
            .Where(path => !solution.Contains($"\"{path}\"", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0, "Add these to Laniakea.slnx:\n" + string.Join("\n", missing));
    }
}
