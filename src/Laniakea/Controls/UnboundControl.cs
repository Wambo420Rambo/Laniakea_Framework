using System.Text.Json.Nodes;
using Laniakea.Model;

namespace Laniakea;

/// <summary>Base for Laniakea UI's own rows that show or do something but hold no saved value (buttons, labels, bars, lines).</summary>
internal abstract class UnboundControl : Control
{
    public override bool Saved => false;
    public override bool ReadOnly => true;
    internal override Type? ValueType => null;
    internal override JsonNode? Save(MemberBinding? member) => null;
    internal override bool Load(MemberBinding? member, JsonNode? json) => false;
    internal override void Restore(MemberBinding member, object? value) { }
}
