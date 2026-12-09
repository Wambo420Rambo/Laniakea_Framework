using Laniakea.Rendering;

namespace Laniakea;

// Dialogs on top of the menu.
public sealed partial class LaniakeaApp<TSettings>
{
    /// <summary>
    /// Asks a yes/no question on top of the menu; <paramref name="onYes"/> runs
    /// on the menu's thread if the user agrees (Esc or <paramref name="no"/> just closes it).
    /// Dialogs show one at a time, in order, while the menu is open. Safe from any thread.
    /// <code>menu.Confirm("Delete config?", "\"Legit\" will be gone for good.", () =&gt; Delete("Legit"), yes: "Delete");</code>
    /// </summary>
    public void Confirm(string title, string message, Action onYes, string yes = "Yes", string no = "Cancel")
    {
        ArgumentNullException.ThrowIfNull(onYes);
        ShowModal(title, (ui, close) =>
        {
            if (message.Length > 0) ui.Text(message, TextStyle.Body, ui.Theme.Ink2);
            ui.Spacer(6f);
            if (ui.Button(yes, "##yes"))
            {
                close();
                onYes();
            }
            ui.Same();
            if (ui.Button(no, "##no")) close();
        });
    }

    /// <summary>
    /// Shows your own dialog on top of the menu: <paramref name="body"/> draws
    /// it each frame with the same widgets as code pages, and calls the
    /// second argument to close it. The screen behind is dimmed and takes no clicks.
    /// <code>menu.ShowModal("Rename", (ui, close) =&gt; { ui.TextBox("Name", ref name); if (ui.Button("Done")) close(); });</code>
    /// </summary>
    public void ShowModal(string title, Action<Ui, Action> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        _file.Panels.Modals.Show(title, body);
    }
}
