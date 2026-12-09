namespace Laniakea.Attach.Sample;

/// <summary>The tool's settings: Laniakea UI builds the menu from these attributes, as in any Laniakea UI app.</summary>
public sealed class Settings
{
    [Page("Tool", Icon = Icon.Monitor)]
    [Section("Look")]
    [Color(Label = "Background")] public System.Numerics.Vector4 Background = new(0.07f, 0.08f, 0.11f, 1f);

    [Toggle(Description = "A counter your own code updates from a background thread.")]
    public bool Counting = true;

    [Label(Label = "Ticks")] public string Ticks => TickCount.ToString();

    [Section("Actions", Column = 1)]
    [Button("Say hello")]
    public void Hello() => LaniakeaMenu.Notify("Hello from your own window", NoticeKind.Success);

    /// <summary>Written by the worker thread in Program.cs; read by the label.</summary>
    public volatile int TickCount;
}
