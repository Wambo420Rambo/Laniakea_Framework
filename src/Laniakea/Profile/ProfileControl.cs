using Laniakea.Host;
using Laniakea.Rendering;

namespace Laniakea;

/// <summary>
/// Draws <see cref="ProfileAttribute"/>: the picture on the left, name and
/// tagline fields on the right, then "Choose picture" and "Remove".
/// </summary>
internal sealed class ProfileControl : Control<UserProfile>
{
    private readonly TextCache<string?> _picture = new(Pictures.PathOf!);
    private bool _pictureSaveFailed;

    private const float Top = 30f;          // below the compact card heading
    private const float AvatarSize = 76f;
    private const float AvatarGap = 16f;
    private const float RemoveWidth = 74f;
    private const float FieldHeight = 28f;
    private const float FieldGap = 8f;
    private const float LabelWidth = 60f;
    private const float ButtonHeight = 26f;

    /// <summary>A null name or tagline (from an edited file) becomes an empty string.</summary>
    public override void Sanitize(ref UserProfile value)
    {
        value ??= new UserProfile();
        value.Name ??= "";
        value.Tagline ??= "";
    }

    /// <inheritdoc/>
    public override bool Wide => true;

    /// <inheritdoc/>
    public override bool FillsCard => true;

    // Avatar beside two fields and the buttons (98 px), then the hint line.
    /// <inheritdoc/>
    public override float Height(Theme theme) => Top + FieldHeight * 2f + FieldGap + 12f + ButtonHeight + 30f;

    /// <inheritdoc/>
    public override void Draw(ControlContext context, ref UserProfile value)
    {
        value ??= new UserProfile();
        var profile = value;
        var theme = context.Theme;
        var painter = context.Painter;
        var bounds = context.Bounds;

        TakePickedPicture(context, profile);

        var picture = _picture.Get(profile.Picture);
        var avatar = new Rect(bounds.X, bounds.Y + Top, AvatarSize, AvatarSize);
        Avatar.Draw(painter, theme, avatar, picture, dot: true);

        var left = avatar.Right + AvatarGap;
        var name = new Rect(left, avatar.Y, bounds.Right - left, FieldHeight);
        var tagline = name.Offset(0f, FieldHeight + FieldGap);
        if (Field(context, name, "Name", profile.Name, "Your name", 24, "name", out var newName))
        {
            profile.Name = newName;
            context.Changed();
        }
        if (Field(context, tagline, "Tagline", profile.Tagline, "A short line", 32, "tagline", out var newTagline))
        {
            profile.Tagline = newTagline;
            context.Changed();
        }

        // The buttons share the field column: "Choose picture" fills what "Remove" leaves.
        var column = new Rect(left + LabelWidth, tagline.Bottom + 12f, bounds.Right - left - LabelWidth, ButtonHeight);
        var hasPicture = profile.Picture is not null;
        var choose = column with { W = hasPicture ? column.W - RemoveWidth - 8f : column.W };
        if (Button(context, choose, "Choose picture", "choose", accent: true))
            Pictures.Choose(context);

        if (hasPicture)
        {
            var remove = new Rect(column.Right - RemoveWidth, column.Y, RemoveWidth, ButtonHeight);
            if (Button(context, remove, "Remove", "remove", accent: false))
            {
                Pictures.Forget(picture);
                profile.Picture = null;
                _pictureSaveFailed = false;
                context.Changed();
            }
        }

        var hint = _pictureSaveFailed ? "Couldn't save the chosen picture; the old picture was kept."
            : picture is not null && !Pictures.TryGet(picture, out _, out _)
            ? "Can't show this picture (missing, damaged or over 16 MB)."
            : "PNG, JPG, BMP or GIF up to 16 MB. Shown in the sidebar.";
        painter.Text(TextStyle.Caption, new Rect(bounds.X, column.Bottom + 10f, bounds.W, 18f), hint, theme.Ink3);
    }

    private static bool Field(ControlContext context, Rect row, string label, string text, string placeholder, int maxLength,
        string part, out string edited)
    {
        context.Painter.Text(TextStyle.Body, row with { W = LabelWidth }, label, context.Theme.Ink2);
        edited = text ?? "";
        return context.TextField(row with { X = row.X + LabelWidth, W = row.W - LabelWidth }, ref edited, placeholder, maxLength, part);
    }

    private static bool Button(ControlContext context, Rect area, string text, string part, bool accent)
    {
        var theme = context.Theme;
        var clicked = context.Clicked(area, out var hovered, part);
        var fill = accent ? (hovered ? theme.AccentTintStrong : theme.AccentTint) : (hovered ? theme.HoverStrong : theme.Hover);
        context.Painter.Fill(area, fill, theme.FrameRadius);
        context.Painter.Border(area, accent ? theme.AccentLine : theme.Line2, theme.FrameRadius);
        context.Painter.Text(TextStyle.Caption, area, text, accent ? theme.Ink : theme.Ink2, Align.Center);
        return clicked;
    }

    private void TakePickedPicture(ControlContext context, UserProfile profile)
    {
        if (!Pictures.TryTakeChosen(context, out var path) || path is null) return;
        var saved = PictureFiles.KeepProfile(path);
        _pictureSaveFailed = saved is null;
        if (saved is null) return;
        Pictures.Forget(Pictures.PathOf(profile.Picture));
        profile.Picture = saved;
        context.Changed();
    }
}
