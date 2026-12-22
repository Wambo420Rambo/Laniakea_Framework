using System.Numerics;
using Laniakea.Input;
using Laniakea.Layout;
using Laniakea.Model;
using Laniakea.Rendering;

namespace Laniakea.Shell;

/// <summary>
/// Left column: app name, search field, page list grouped under headings, Unload button
/// (search and Unload can be turned off in <see cref="LaniakeaOptions.MenuParts"/>).
/// A page list too long for the sidebar scrolls with the mouse wheel.
/// </summary>
internal sealed class Sidebar(MenuModel model, LaniakeaOptions options, Interaction interaction, Skin skin)
{
    private readonly TextCache<string?> _picture = new(PictureFiles.Resolve!);

    private Theme t => skin.Theme;
    private readonly ScrollArea _scroll = new(skin);
    private readonly SearchBox _search = new(skin, model, interaction);

    public UnloadButton Unload { get; } = new(skin, options.PanicKey);

    /// <summary>Clears the search field (the menu was hidden).</summary>
    public void ClearSearch() => _search.Clear();

    /// <summary>
    /// Draws the sidebar in <paramref name="area"/>. <paramref name="current"/> is updated when a page is
    /// clicked; <paramref name="jump"/> is set when a search result or the profile card was picked.
    /// Returns true when Unload was confirmed.
    /// </summary>
    public bool Draw(Painter p, Rect area, ref Page current, out SearchResult? jump)
    {
        jump = null;
        DrawBackground(p, area);

        var inner = new Rect(area.X + t.SidebarPadding, area.Y, area.W - t.SidebarPadding * 2f, area.H);
        DrawBrand(p, new Rect(inner.X, area.Y + t.SidebarPaddingY, inner.W, t.BrandHeight));

        // At the bottom: the profile card (if any), above it the Unload divider and button.
        var bottom = area.Bottom - t.SidebarPaddingY;
        if (model.Profile is { } profile)
        {
            var card = new Rect(inner.X, bottom - t.ProfileCardHeight, inner.W, t.ProfileCardHeight);
            if (DrawProfile(p, card, profile))
                jump = profile;
            bottom = card.Y - t.SectionGap;
        }
        var showUnload = options.Has(MenuParts.UnloadButton);
        var unloadHeight = showUnload ? t.ItemInset + t.ButtonHeight : 0f;
        var unload = new Rect(inner.X, bottom - unloadHeight, inner.W, unloadHeight);

        // The page list fills the space between the brand (or the search field) and the Unload divider.
        var search = options.Has(MenuParts.Search);
        var top = area.Y + (search ? t.NavTop : t.SearchTop);
        var list = new Rect(inner.X, top, inner.W, unload.Y - t.ItemInset - top);
        if (search)
            jump ??= _search.DrawField(p, new Rect(inner.X, area.Y + t.SearchTop, inner.W, t.SearchHeight));
        if (_search.Active)
            jump ??= _search.DrawResults(p, list);
        else
            DrawPages(p, list, ref current);

        return showUnload && Unload.Draw(p, unload, blocked: interaction.PopupOpen);
    }

    /// <summary>Only the search, for the developer's own sidebar or layout. True while the matches show in <paramref name="results"/>.</summary>
    public bool DrawSearch(Painter p, Rect field, Rect results, out SearchResult? jump)
    {
        jump = _search.DrawField(p, field);
        if (!_search.Active) return false;
        jump ??= _search.DrawResults(p, results);
        return true;
    }

    // Reference profile card: avatar, name, tagline. Clicking it opens the profile editor.
    private bool DrawProfile(Painter p, Rect card, SearchResult target)
    {
        var profile = target.Row!.Member!.Get() as UserProfile ?? new UserProfile();
        var clicked = false;
        var hovered = false;
        if (!interaction.PopupOpen)
            clicked = Interact.Clicked("##profile", card, card, out hovered);
        if (hovered) Interact.HandCursor();

        p.Fill(card, hovered ? t.Hover : Painter.WithAlpha(t.Ink, 0.025f), t.CardRadius);
        p.Border(card, hovered ? t.Line2 : t.Line, t.CardRadius);
        var avatar = new Rect(card.X + 8f, card.Y + 8f, card.H - 16f, card.H - 16f);
        Avatar.Draw(p, t, avatar, _picture.Get(profile.Picture), dot: true);

        var textX = avatar.Right + 8f;
        var textW = card.Right - textX - 8f;
        p.Text(TextStyle.Body, new Rect(textX, card.Y + 8f, textW, 20f), string.IsNullOrEmpty(profile.Name) ? "operator" : profile.Name, t.Ink);
        p.Text(TextStyle.Caption, new Rect(textX, card.Y + 29f, textW, 17f), hovered ? "Edit profile" : profile.Tagline ?? "", t.Ink2);
        return clicked;
    }

    /// <summary>The sidebar's colours and its right edge, also under the developer's own sidebar.</summary>
    public void DrawBackground(Painter p, Rect area)
    {
        // The gradient covers the whole strip; a fill under it would double a see-through sidebar's alpha.
        if (t.Sidebar.W >= 1f) p.Fill(area, t.Sidebar, t.WindowRadius, Corners.Left);
        p.VerticalGradientLeftRounded(area, t.SidebarTop, t.Sidebar, t.SidebarBottom, t.WindowRadius);
        p.Divider(new Vector2(area.Right, area.Y), new Vector2(area.Right, area.Bottom), t.Line);
    }

    private void DrawBrand(Painter p, Rect brand)
    {
        var mark = new Vector2(brand.X + 7f, brand.Y + brand.H * 0.5f);
        p.Diamond(mark, 7f, t.Accent2);
        p.Diamond(mark, 3f, t.Sidebar with { W = 1f }); // a solid hole, even on a see-through sidebar
        p.Text(TextStyle.Title, new Rect(brand.X + 22f, brand.Y, brand.W - 22f, brand.H), options.Title, t.Ink);
    }

    private void DrawPages(Painter p, Rect list, ref Page current)
    {
        _scroll.Update(list, ContentHeight(), enabled: !interaction.PopupOpen);

        p.PushClip(list);
        var y = list.Y - _scroll.Offset;
        for (var g = 0; g < model.Groups.Count; g++)
        {
            var group = model.Groups[g];
            if (group.Heading is { } heading)
            {
                p.Literal(TextStyle.Caption, new Rect(list.X + t.ItemInset, y, list.W - t.ItemInset, t.GroupLabelHeight),
                    Host.LaniakeaContext.Current.Heading(group.Name!, heading), t.Ink3);
                y += t.GroupLabelHeight + t.GroupLabelGap;
            }

            for (var i = 0; i < group.Pages.Count; i++)
            {
                var page = group.Pages[i];
                var item = new Rect(list.X, y, list.W, t.NavItemHeight);
                if (DrawPageItem(p, item, list, page, ReferenceEquals(page, current)))
                    current = page;
                y += t.NavItemHeight + t.NavItemGap;
            }

            y += t.GroupGap;
        }
        p.PopClip();

        _scroll.DrawBar(p, list, ContentHeight(), t.SidebarPadding);
    }

    // Same steps as DrawPages, without the last group's trailing gaps.
    private float ContentHeight()
    {
        var height = 0f;
        for (var g = 0; g < model.Groups.Count; g++)
        {
            var group = model.Groups[g];
            if (group.Name is not null) height += t.GroupLabelHeight + t.GroupLabelGap;
            height += group.Pages.Count * (t.NavItemHeight + t.NavItemGap) + t.GroupGap;
        }
        return MathF.Max(0f, height - t.GroupGap - t.NavItemGap);
    }

    private bool DrawPageItem(Painter p, Rect item, Rect visible, Page page, bool active)
    {
        var clicked = false;
        var hovered = false;
        if (!interaction.PopupOpen)
            clicked = Interact.Clicked(page.NavId, item, visible, out hovered);
        hovered &= !active;
        if (hovered) Interact.HandCursor();

        if (active)
        {
            p.Fill(item, t.AccentTint, t.FrameRadius);
            var barHeight = t.NavIconSize;
            p.Fill(new Rect(item.X, item.Center.Y - barHeight * 0.5f, 2f, barHeight), t.Accent, 1f);
        }
        else if (hovered)
        {
            p.Fill(item, t.Hover, t.FrameRadius);
        }

        var iconTop = item.Y + (item.H - t.NavIconSize) * 0.5f;
        p.Icon(page.Icon, page.IconName, new Rect(item.X + t.ItemInset, iconTop, t.NavIconSize, t.NavIconSize), active ? t.Accent : t.Ink2);

        var textX = item.X + t.ItemInset + t.NavIconSize + t.ItemInset;
        p.Text(TextStyle.Body, new Rect(textX, item.Y, item.Right - textX, item.H), page.Name,
            active || hovered ? t.Ink : t.Ink2);

        return clicked;
    }
}
