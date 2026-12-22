using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Lists;

// The ordinary Control<T> codec is deliberately unchanged for snapshots,
// change tracking and undo. Only external storage/transport uses this filter.
internal interface IListTransfer
{
    bool Protects(ListTransfer transfer);
    JsonNode? ExternalJson(MemberBinding member, ListTransfer transfer);
    bool TryLoadDisk(MemberBinding member, JsonNode json);
    bool TryBridgeText(MemberBinding member, int maxBytes, out string value);
    bool LacksKeys(JsonNode json);
}

internal sealed partial class ListControl<T> : IListTransfer
{
    private static readonly Lazy<ListProjection> Projection = new(() => new(typeof(List<T>)));

    bool IListTransfer.Protects(ListTransfer transfer) => Projection.Value.Protects(transfer);

    bool IListTransfer.LacksKeys(JsonNode json) => Projection.Value.LacksKeys(json);

    // A null list from a file or code keeps the list: the editor always works on one.
    internal override bool LoadsNull => false;

    JsonNode? IListTransfer.ExternalJson(MemberBinding member, ListTransfer transfer)
    {
        try
        {
            return JsonSerializer.SerializeToNode(member.Get<List<T>>(), ValueJson.Info<List<T>>(Projection.Value.For(transfer)));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // A user converter's diagnostic can itself contain a local value.
            // Treat it like a failed write; never replace the previous file.
            throw ListProjection.Unavailable();
        }
    }

    bool IListTransfer.TryLoadDisk(MemberBinding member, JsonNode json)
    {
        if (json is not JsonArray) return false;
        List<T>? parsed;
        try { parsed = json.Deserialize(ValueJson.Info<List<T>>(Projection.Value.For(ListTransfer.Disk))); }
        catch (Exception error) when (error is not OutOfMemoryException) { return false; }
        if (parsed is not { } loaded) return false;
        Sanitize(ref loaded);
        member.Set(loaded);
        return true;
    }

    bool IListTransfer.TryBridgeText(MemberBinding member, int maxBytes, out string value)
    {
        try
        {
            var list = member.Get<List<T>>();
            value = list is null ? "" : BoundedJson.Write(list, ValueJson.Info<List<T>>(Projection.Value.For(ListTransfer.Bridge)), maxBytes);
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            value = "";
            return false;
        }
    }
}
