using ImGuiNET;
using Laniakea;
using Laniakea.Rendering;

/// <summary>The "Widgets" code page: every newer widget once, and an FPS graph panel.</summary>
internal static class WidgetsPage
{
    // Texts made once: a table reads them every frame.
    private sealed record Player(string Name, int Kills, int Ping)
    {
        public string KillsText { get; } = Kills.ToString();
        public string PingText { get; } = Ping + " ms";
    }

    private static readonly string[] PlayerActions = ["Copy name", "Kick"];

    public static void Add(LaniakeaApp<Settings> menu)
    {
        var players = new List<Player> { new("Alice", 21, 34), new("Bob", 9, 80), new("Cleo", 15, 12), new("Dmitri", 30, 55), new("Eve", 2, 140) };
        var columns = new[]
        {
            new TableColumn<Player>("Name", p => p.Name),
            new TableColumn<Player>("Kills", p => p.KillsText) { Width = 70, SortBy = p => p.Kills, AlignRight = true },
            new TableColumn<Player>("Ping", p => p.PingText) { Width = 80, SortBy = p => p.Ping, AlignRight = true },
        };
        var selected = -1;
        var delay = 250;
        var fov = 90f;
        var message = "";
        var date = DateOnly.FromDateTime(DateTime.Today);
        var time = new TimeOnly(20, 0);
        var fps = new History(120);

        menu.Pages.Add("Widgets", ui =>
        {
            ui.Number("Delay", ref delay, 0, 5000, 50, " ms");
            ui.Number("Field of view", ref fov, 60f, 120f, 0.5f, "0.0");
            ui.TextArea("Message", ref message, 3, "Several lines");
            ui.Date("Match day", ref date);
            ui.Time("Starts at", ref time);
            ui.Table("players", players, columns, ref selected, visibleRows: 4);
            switch (ui.ContextMenu("player", PlayerActions))
            {
                case 0 when selected >= 0: Clipboard.SetText(players[selected].Name); break;
                case 1 when selected >= 0:
                    var name = players[selected].Name;
                    menu.Confirm("Kick player?", $"{name} leaves the match.", () => LaniakeaMenu.Notify($"Kicked {name}"), yes: "Kick");
                    break;
            }
            if (ui.Tree("Teams"))
            {
                if (ui.Tree("Red")) { ui.Text("Alice, Bob"); ui.TreeEnd(); }
                if (ui.Tree("Blue")) { ui.Text("Cleo, Dmitri, Eve"); ui.TreeEnd(); }
                ui.TreeEnd();
            }
            ui.Graph("Frame rate", fps, min: 0f, suffix: " fps");
        }, Icon.Layers, "Code");

        // A HUD graph: fed every frame from the panel itself.
        var panel = menu.Panels.Add("FPS", ui =>
        {
            fps.Add(ImGui.GetIO().Framerate);
            ui.Graph("Frame rate", fps, min: 0f, height: 50f, suffix: " fps");
        }, position: new System.Numerics.Vector2(40, 540), size: new System.Numerics.Vector2(220, 110));
        panel.ShowsWhenClosed = true;
        panel.Closable = true;
    }
}
