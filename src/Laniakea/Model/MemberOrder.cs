namespace Laniakea.Model;

/// <summary>Finds the members of a settings class that carry Laniakea UI attributes, in source order.</summary>
internal static class MemberOrder
{
    // Reflection order is not guaranteed, so sort by the [CallerLineNumber]
    // every Laniakea UI attribute records. Members of a base class come first (they
    // live in another file, so their line numbers can't be mixed with ours).
    // A partial class spread over files keeps each file's members together,
    // files in order of their names: Settings.cs, then Settings.Visuals.cs.
    public static IEnumerable<SettingsMember> InFileOrder(Type type)
    {
        var depthOf = new Dictionary<Type, int>();
        var depth = 0;
        var chain = new List<Type>();
        for (var t = type; t is not null && t != typeof(object); t = t.BaseType) chain.Insert(0, t);
        foreach (var t in chain) depthOf[t] = depth++;

        return Shapes.Of(type)
            .Select(member => (member, source: First(member)))
            .Where(entry => entry.source is not null)
            .GroupBy(entry => entry.member.DeclaringType)
            .SelectMany(group => Ranked(group.Select(entry =>
                (entry.member, depthOf.GetValueOrDefault(group.Key), entry.source!.Value.File, entry.source.Value.Line)).ToList()))
            .Select(entry => { RequirePublicInstance(entry.member); return entry; })
            .OrderBy(entry => entry.depth)
            .ThenBy(entry => entry.rank)
            .ThenBy(entry => entry.Line)
            .Select(entry => entry.member);
    }

    // Numbers the files of one class; a member whose attribute didn't say its file goes with the first.
    private static IEnumerable<(SettingsMember member, int depth, int rank, int Line)> Ranked(
        List<(SettingsMember member, int depth, string? File, int Line)> entries)
    {
        var files = entries.Select(e => e.File).OfType<string>().Distinct()
            .OrderBy(f => Path.GetFileNameWithoutExtension(f.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f, StringComparer.Ordinal).ToList();
        return entries.Select(e => (e.member, e.depth, e.File is null ? 0 : files.IndexOf(e.File), e.Line));
    }

    // The earliest attribute on the member, and its file.
    private static (string? File, int Line)? First(SettingsMember member)
    {
        (string? File, int Line)?[] places =
        [
            member.Attribute<PageAttribute>() is { } page ? (page.File, page.Line) : null,
            member.Attribute<TabAttribute>() is { } tab ? (tab.File, tab.Line) : null,
            member.Attribute<SectionAttribute>() is { } section ? (section.File, section.Line) : null,
            member.Attribute<SeparatorAttribute>() is { } separator ? (separator.File, separator.Line) : null,
            member.Attribute<ControlAttribute>() is { } control ? (control.File, control.Line) : null,
        ];
        var found = places.Where(p => p is not null).Select(p => p!.Value).ToList();
        if (found.Count == 0) return null;
        var line = found.Min(p => p.Line);
        return (found.Select(p => p.File).FirstOrDefault(f => f is not null), line);
    }

    // The menu reads and writes the settings object, so a private or static
    // member with a Laniakea UI attribute would silently be left out.
    private static void RequirePublicInstance(SettingsMember member)
    {
        var problem = !member.IsPublic ? "is not public" : member.IsStatic ? "is static" : null;
        if (problem is not null)
            throw new InvalidOperationException(
                $"{member.DeclaringType.Name}.{member.Name} has a Laniakea UI attribute but {problem}. " +
                "Menu members must be public instance fields, properties or methods.");
    }
}
