using System.Text.Json;
using System.Text.Json.Nodes;
using Laniakea.Lists;
using Laniakea.Model;
using Laniakea.Persistence;

namespace Laniakea.Controls;

/// <summary>
/// The "control" behind <see cref="SavedAttribute"/>: saved and loaded like any row, never drawn.
/// A value whose item classes mark fields <see cref="NotSavedAttribute"/>, <see cref="NotSharedAttribute"/>
/// or a key (a <c>[Saved] List&lt;Waypoint&gt;</c>, say) goes through the same filter as a
/// <c>[ListOf]</c> list: those fields stay out of the file, config codes and the bridge.
/// </summary>
internal sealed class SavedOnlyControl<T> : Control<T>, IListTransfer
{
    // Only a type with such field rules is filtered; any other value is saved exactly as before.
    private static readonly Lazy<ListProjection?> Projection = new(() =>
    {
        try
        {
            return new ListProjection(typeof(T));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return null; // Treat failed inspection as protected on every external path.
        }
    });

    public override bool Hidden => true;

    public override float Height(Theme theme) => 0f;

    public override void Draw(ControlContext context, ref T value) { }

    bool IListTransfer.Protects(ListTransfer transfer) => Projection.Value?.Protects(transfer) ?? true;

    bool IListTransfer.LacksKeys(JsonNode json) => Projection.Value?.LacksKeys(json) ?? true;

    JsonNode? IListTransfer.ExternalJson(MemberBinding member, ListTransfer transfer)
    {
        try
        {
            return JsonSerializer.SerializeToNode(member.Get<T>(), ValueJson.Info<T>((Projection.Value ?? throw ListProjection.Unavailable()).For(transfer)));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            throw ListProjection.Unavailable(); // never fall back to the unfiltered value
        }
    }

    bool IListTransfer.TryLoadDisk(MemberBinding member, JsonNode json)
    {
        T? loaded;
        try { loaded = json.Deserialize(ValueJson.Info<T>((Projection.Value ?? throw ListProjection.Unavailable()).For(ListTransfer.Disk))); }
        catch (Exception error) when (error is not OutOfMemoryException) { return false; }
        if (loaded is null) return false;
        var value = loaded;
        Sanitize(ref value);
        member.Set(value);
        return true;
    }

    bool IListTransfer.TryBridgeText(MemberBinding member, int maxBytes, out string value)
    {
        try
        {
            var live = member.Get<T>();
            value = live is null ? "" : BoundedJson.Write(live, ValueJson.Info<T>((Projection.Value ?? throw ListProjection.Unavailable()).For(ListTransfer.Bridge)), maxBytes);
            return true;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            value = "";
            return false;
        }
    }
}
