using System;
using System.Collections.Generic;
using System.IO;

namespace Laniakea.Tests.Shared;

/// <summary>The cases in wire-vectors.txt, shared by the menu's and the game side's tests.</summary>
internal static class WireVectors
{
    public sealed class Case(string name)
    {
        public string Name { get; } = name;
        public string Wire { get; set; } = "";
        public List<string> Fields { get; } = new List<string>();
        public bool SplitOnly { get; set; }
        public override string ToString() => Name;
    }

    public static IReadOnlyList<Case> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "wire-vectors.txt");
        var cases = new List<Case>();
        Case? current = null;
        foreach (var raw in File.ReadAllLines(path))
        {
            if (raw.Length == 0 || raw.StartsWith("#", StringComparison.Ordinal)) continue;
            if (raw.StartsWith("case: ", StringComparison.Ordinal)) cases.Add(current = new Case(raw.Substring(6)));
            else if (current is null) throw new InvalidDataException("wire-vectors.txt: a line before the first case: " + raw);
            else if (raw == "split-only") current.SplitOnly = true;
            else if (raw.StartsWith("wire: ", StringComparison.Ordinal)) current.Wire = Decode(raw.Substring(6));
            else if (raw == "field:") current.Fields.Add("");
            else if (raw.StartsWith("field: ", StringComparison.Ordinal)) current.Fields.Add(Decode(raw.Substring(7)));
            else throw new InvalidDataException("wire-vectors.txt: unknown line: " + raw);
        }

        return cases;
    }

    private static string Decode(string text) => text.Replace('⇥', '\t').Replace('↵', '\n').Replace('␍', '\r');
}
