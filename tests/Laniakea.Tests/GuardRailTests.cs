using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Laniakea.Tests;

/// <summary>
/// Rules that keep fixed things fixed. Each one fails the build the moment it
/// is broken, so nobody has to audit for it again.
/// </summary>
public class GuardRailTests
{
    private static readonly Assembly Library = typeof(LaniakeaMenu).Assembly;

    // The only statics allowed to change: which app's context is current.
    private static readonly HashSet<string> AllowedStatics =
    [
        "Laniakea.Host.LaniakeaContext._current",
        "Laniakea.Host.LaniakeaContext._running", // one running app per process
        "Laniakea.Model.Shapes.Generated", // type metadata from the source generator, the same for every app
        "Laniakea.Model.Shapes.Reflected", // the same, read by reflection once per type
        "Laniakea.Model.TypeOps.Known", // typed operations per value type, made from code, the same for every app
        "Laniakea.Model.TypeOps.Lists", // the same, List<T> by item type
        "Laniakea.Model.TypeOps.Reflected", // the same, made by reflection once per type (no generated code)
    ];

    [Fact]
    public void No_mutable_static_state_outside_the_app_context()
    {
        var found = new List<string>();
        foreach (var type in Library.GetTypes())
        {
            if (type.IsDefined(typeof(CompilerGeneratedAttribute))) continue;
            foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (field.IsLiteral || field.IsDefined(typeof(CompilerGeneratedAttribute))) continue;
                var name = $"{type.FullName}.{field.Name}";
                if (AllowedStatics.Contains(name)) continue;
                if (!field.IsInitOnly) found.Add(name + " (not readonly)");
                else if (IsMutableCollection(field.FieldType)) found.Add(name + " (a collection that can change)");
            }
        }

        Assert.True(found.Count == 0, "Mutable statics (move them into LaniakeaContext):\n" + string.Join("\n", found));
    }

    // The list above can't go stale: every name in it is a static field that still exists.
    [Fact]
    public void Every_allowed_static_still_exists()
    {
        var missing = AllowedStatics.Where(name =>
        {
            var dot = name.LastIndexOf('.');
            return Library.GetType(name[..dot])?.GetField(name[(dot + 1)..], BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) is null;
        }).ToList();
        Assert.True(missing.Count == 0, "Allowed statics that no longer exist:\n" + string.Join("\n", missing));
    }

    // Arrays and read-only/frozen collections hold fixed data; lists, dictionaries and sets are state.
    private static bool IsMutableCollection(Type type)
    {
        if (type.IsArray || type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type)) return false;
        if (type.Namespace == "System.Collections.Frozen" || type.Name.StartsWith("ReadOnly", StringComparison.Ordinal)
            || type.Name.StartsWith("IReadOnly", StringComparison.Ordinal) || type.Name.StartsWith("Immutable", StringComparison.Ordinal))
            return false;
        return true;
    }

    [Fact]
    public void No_source_file_is_over_200_lines()
    {
        var src = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src"));
        var tooLong = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(file => (File: Path.GetRelativePath(src, file), Lines: File.ReadLines(file).Count()))
            .Where(f => f.Lines > 200 && f.File != Path.Combine("Laniakea", "Key.cs")) // one documented value per key; nothing to split
            .Select(f => $"{f.File}: {f.Lines}")
            .ToList();
        Assert.True(tooLong.Count == 0, "Split these files (one job each):\n" + string.Join("\n", tooLong));
    }

    // Laniakea UI draws with its own DX11 overlay: these packages must never come back into the library.
    [Fact]
    public void Library_does_not_depend_on_ClickableTransparentOverlay_or_ImageSharp()
    {
        var names = Library.GetReferencedAssemblies().Select(name => name.Name ?? "").ToList();
        Assert.DoesNotContain(names, name => name.StartsWith("ClickableTransparentOverlay", StringComparison.Ordinal));
        Assert.DoesNotContain(names, name => name.StartsWith("SixLabors", StringComparison.Ordinal));

        var project = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Laniakea/Laniakea.csproj")));
        Assert.DoesNotContain("ClickableTransparentOverlay", project);
        Assert.DoesNotContain("SixLabors", project);

        var deps = Path.Combine(AppContext.BaseDirectory, "../../../../../src/Laniakea/bin/Debug/net10.0-windows/Laniakea.deps.json");
        if (File.Exists(deps))
        {
            var text = File.ReadAllText(deps);
            Assert.DoesNotContain("ClickableTransparentOverlay", text);
            Assert.DoesNotContain("SixLabors", text);
        }
    }

    [Fact]
    public void Only_the_legacy_bridge_security_shim_uses_DllImport()
    {
        var source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src"));
        // The shipping menu can use source-generated LibraryImport. The
        // dependency-free netstandard2.0 bridge cannot, including on .NET
        // Framework 4.8 and Unity hosts, so whitelist only its owner check.
        var shim = Path.Combine("Laniakea.Bridge", "LaniakeaLink.PipeTrust.cs");
        var found = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(file => File.ReadAllText(file).Contains("[DllImport"))
            .Select(file => Path.GetRelativePath(source, file));
        Assert.Equal(shim, Assert.Single(found));

        var imports = typeof(Laniakea.Bridge.LaniakeaLink).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static))
            .Where(method => method.IsDefined(typeof(System.Runtime.InteropServices.DllImportAttribute)))
            .Select(method => method.Name).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["EqualSid", "GetCurrentProcess", "GetSecurityInfo", "GetTokenInformation", "LocalFree", "OpenProcessToken"], imports);
    }
}
