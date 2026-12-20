using ImGuiNET;
using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>Draws <see cref="PictureAttribute"/>: thumbnail, "Choose" and a remove (×) button.</summary>
internal sealed class PictureControl : Control<string>
{
    private readonly TextCache<string?> _path = new(Pictures.PathOf!);
    private string? _baseName;

    // A saved null is "no picture", so it loads (and resets) as null.
    internal override bool LoadsNull => true;

    private const float ThumbWidth = 44f;
    private const float Gap = 6f;

    public override void Draw(ControlContext context, ref string value)
    {
        var theme = context.Theme;
        var painter = context.Painter;
        var bounds = context.Bounds;
        var baseName = _baseName ??= PictureFiles.BaseNameFor(context.Key);

        if (Pictures.TryTakeChosen(context, out var picked) && picked is not null)
        {
            if (PictureFiles.KeepSnapshot(picked, baseName) is { } saved)
            {
                Pictures.Forget(Pictures.PathOf(value));
                value = saved;
            }
            else
            {
                Notifications.Show("Couldn't save the chosen picture; the old picture was kept.", NoticeKind.Error);
            }
        }

        var path = _path.Get(value);
        var thumb = new Rect(bounds.X, bounds.Y + 1f, ThumbWidth, bounds.H - 2f);
        var broken = path is not null && !Pictures.TryGet(path, out _, out _);
        if (path is not null && Pictures.TryGet(path, out var texture, out var size))
            painter.Image(thumb, texture, size, theme.FrameRadius);
        else
            painter.Fill(thumb, theme.Hover, theme.FrameRadius);
        painter.Border(thumb, broken ? Painter.WithAlpha(theme.Danger, 0.7f) : theme.Line2, theme.FrameRadius);
        if (path is null)
            painter.Text(TextStyle.Caption, thumb, "None", theme.Ink3, Align.Center);
        if (broken && thumb.Contains(context.Mouse))
            Tooltip.Show("Can't show this picture (missing, damaged or over 16 MB).");

        var hasPicture = value is not null;
        var removeWidth = hasPicture ? bounds.H : 0f;
        var choose = new Rect(thumb.Right + Gap, thumb.Y, bounds.Right - thumb.Right - Gap - (hasPicture ? removeWidth + Gap : 0f), thumb.H);
        if (ButtonView.Draw(context, choose, hasPicture ? "Change" : "Choose", "choose", ButtonStyle.Accent))
            Pictures.Choose(context);

        if (!hasPicture) return;
        var remove = new Rect(bounds.Right - removeWidth, thumb.Y, removeWidth, thumb.H);
        if (ButtonView.Draw(context, remove, "×", "remove", ButtonStyle.Plain))
        {
            Pictures.Forget(path);
            // Clear only the setting. Older configs and Undo may still use the asset.
            value = null!;
        }
    }
}
