namespace Laniakea;

/// <summary>How a button looks: <c>[Button("Delete all", Style = ButtonStyle.Danger)]</c>.</summary>
public enum ButtonStyle
{
    /// <summary>Laniakea picks: accent for a full-width button, plain beside a label.</summary>
    Auto,
    /// <summary>A plain button.</summary>
    Plain,
    /// <summary>The main action: accent-tinted.</summary>
    Accent,
    /// <summary>Something that deletes or can't be undone: red.</summary>
    Danger,
    /// <summary>Something that saves or confirms: green (the theme's Mint, like a success notification).</summary>
    Success,
}
