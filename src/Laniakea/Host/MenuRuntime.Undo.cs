using ImGuiNET;
using Laniakea.Model;

namespace Laniakea.Host;

// Once a frame: a right-click reset, Ctrl+Z (undo), Ctrl+Y and Ctrl+Shift+Z (redo).
internal sealed partial class MenuRuntime
{
    // A right-clicked row goes back to its default; Ctrl+Z (menu open, not typing) undoes the last change,
    // Ctrl+Y or Ctrl+Shift+Z redoes it.
    // Either can be turned off in LaniakeaOptions.MenuParts.
    private void UndoAndReset()
    {
        if (_interaction.ResetRequested is { } row)
        {
            _interaction.ResetRequested = null;
            if (_options.Has(MenuParts.ResetOnRightClick) && TryReset(row))
            {
                _file.MarkChanged(Environment.TickCount64);
                Notice(_options.Has(MenuParts.Undo)
                    ? $"{row.Label} is back to its default (Ctrl+Z to undo)"
                    : $"{row.Label} is back to its default", NoticeKind.Info);
            }
        }

        if (_pickerSuspendsKeys || !_options.Has(MenuParts.Undo) || !Menu.Visible || _interaction.Typing || _interaction.Capturing) return;
        var io = ImGui.GetIO();
        if (!io.KeyCtrl) return;
        var z = ImGui.IsKeyPressed(ImGuiKey.Z, false);
        if (ImGui.IsKeyPressed(ImGuiKey.Y, false) || (z && io.KeyShift))
        {
            Redo();
            return;
        }

        if (!z) return;
        if (_changes.Undo() is not { } undone)
        {
            Notice("Nothing to undo", NoticeKind.Info);
            return;
        }

        _file.MarkChanged(Environment.TickCount64);
        Notice(undone.Length == 1 ? $"Undid {undone[0].Label}" : $"Undid {undone.Length} changes", NoticeKind.Info);
    }

    // A reset that fails (a custom control's codec, say) is reported like a handler error; the menu stays open.
    private bool TryReset(Row row)
    {
        try
        {
            return _changes.ResetRow(row);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Faults.Report($"Resetting {row.Label}", error);
            return false;
        }
    }

    private void Redo()
    {
        if (_changes.Redo() is not { } redone)
        {
            Notice("Nothing to redo", NoticeKind.Info);
            return;
        }

        _file.MarkChanged(Environment.TickCount64);
        Notice(redone.Length == 1 ? $"Redid {redone[0].Label}" : $"Redid {redone.Length} changes", NoticeKind.Info);
    }
}
