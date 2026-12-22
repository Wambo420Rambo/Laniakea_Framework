using System.Text.Json;
using System.Text.Json.Nodes;

namespace Laniakea.Persistence;

internal sealed partial class SettingsFile
{
    private string Text()
    {
        var document = new JsonObject { ["version"] = Version };
        foreach (var store in Stores)
            if (store == Model.Rows.UserStore || Rows(store).Any(row => row.Saved))
            {
                var section = SettingsJson.Write(Rows(store), leftOut: ReportLeftOut);
                RestoreUnreadable(store, section);
                document[store] = section;
            }
        // Values read from the file whose Saved<T> isn't made yet count too (SavedValues.Write keeps them).
        if (Values.Write() is { Count: > 0 } values) document["values"] = values;
        var window = new JsonObject();
        if (WindowSize is { } size)
        {
            window["width"] = MathF.Round(size.X);
            window["height"] = MathF.Round(size.Y);
        }

        if (WindowPosition is { } position)
        {
            window["x"] = MathF.Round(position.X);
            window["y"] = MathF.Round(position.Y);
        }

        if (window.Count > 0) document["window"] = window;

        return FileLimits.CheckedText(document.ToJsonString(Indented), FileLimits.SettingsBytes, "settings file");
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Puts every setting back to what a new settings object has.</summary>
    public void Reset(long now)
    {
        if (createDefaults is null) return;

        var defaults = createDefaults();
        foreach (var row in UserRows.Where(row => row.Saved))
            row.Control.Load(row.Member!, row.Control.Save(row.Member!.For(defaults)));
        foreach (var row in UserRows.Where(row => row.Hotkey is not null))
            row.Hotkey!.Key = row.Hotkey.Default;
        _unreadable.RemoveAll(item => item.Row.Store == Model.Rows.UserStore);
        changes?.CheckAndSettle(ChangeReason.Reset);
        MarkChanged(now);
    }
}
