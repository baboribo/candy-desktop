using Candy.Desktop.Logic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osuTK;

namespace Candy.Desktop.UI;

public partial class NavigationRail : CompositeDrawable
{
    public const float RailWidth = 213;
    private readonly MusicSession session;
    private readonly Action<Page> navigate;
    private readonly Dictionary<Page, RailLink> links = [];
    private readonly Container nextCard = new() { RelativeSizeAxes = Axes.X, Height = 64 };
    private TextureStore textures = null!;
    private string? nextId;

    public NavigationRail(MusicSession session, Action<Page> navigate)
    {
        this.session = session;
        this.navigate = navigate;
        Width = RailWidth;
        RelativeSizeAxes = Axes.Y;
    }

    [BackgroundDependencyLoader]
    private void load(TextureStore textures)
    {
        this.textures = textures;
        AddInternal(Look.Fill("#151719"));
        AddInternal(new Box { Anchor = Anchor.TopRight, Origin = Anchor.TopRight, RelativeSizeAxes = Axes.Y, Width = 1, Colour = Look.C("#303235") });
        var brand = new ClickableContainer { Position = new Vector2(18, 15), Size = new Vector2(173, 63), Action = () => navigate(Page.Discover) };
        brand.Add(new Sprite { Size = new Vector2(53), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Texture = textures.Get("candy-mark") });
        var name = Look.Text("Candy", 44, bold: true, italic: true);
        name.Position = new Vector2(56, 0);
        brand.Add(name);
        var sub = Look.Text("MUSIC PLAYER", 10, "#B4BAAD", true);
        sub.Spacing = new Vector2(1.5f, 0);
        sub.Position = new Vector2(59, 42);
        brand.Add(sub);
        AddInternal(brand);

        group("메뉴", 112);
        link(Page.Discover, "둘러보기", FontAwesome.Regular.Compass, 137);
        link(Page.Search, "음악 검색", FontAwesome.Solid.Search, 183);
        group("내 라이브러리", 269);
        link(Page.Saved, "좋아요 표시한 곡", FontAwesome.Regular.Heart, 293);
        link(Page.History, "최근 재생", FontAwesome.Solid.History, 339);
        link(Page.Playlists, "플레이리스트", FontAwesome.Solid.LayerGroup, 385);
        link(Page.Queue, "재생 대기열", FontAwesome.Solid.Stream, 431);
        var next = new ClickableContainer
        {
            Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft, Position = new Vector2(17, -20),
            Size = new Vector2(RailWidth - 35, 93), Action = () => navigate(Page.Queue),
        };
        next.Add(new Box { RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.C(Look.Line) });
        var caption = Look.Text("UP NEXT", 12, Look.Muted, true);
        caption.Spacing = new Vector2(1.2f,0);
        caption.Position = new Vector2(3, 15);
        next.Add(caption);
        var arrow = Look.Icon(FontAwesome.Solid.ArrowRight, 11, Look.Muted);
        arrow.Anchor = arrow.Origin = Anchor.TopRight; arrow.Position = new Vector2(-4, 16);
        next.Add(arrow);
        nextCard.Y = 32;
        next.Add(nextCard);
        AddInternal(next);
        session.Changed += updateNext;
        updateNext();
    }

    private void group(string text, float y)
    {
        var label = Look.Text(text, 14, "#8F9595", true);
        label.Position = new Vector2(25, y);
        AddInternal(label);
    }

    private void link(Page page, string title, IconUsage icon, float y)
    {
        var item = new RailLink(title, icon, () => navigate(page))
        { Size = new Vector2(RailWidth - 26, 42), Position = new Vector2(13, y) };
        links[page] = item;
        AddInternal(item);
    }

    public void Select(Page page)
    {
        foreach (var (key, link) in links) link.SetActive(key == page);
    }

    private void updateNext()
    {
        var song = session.Queue.FirstOrDefault();
        if (song?.Id == nextId && nextCard.Count > 0) return;
        nextId = song?.Id;
        nextCard.Clear();
        if (song == null)
        {
            var empty = Look.Text("대기열이 비어 있어요", 14, Look.Muted);
            empty.X = 3; empty.Y = 15;
            nextCard.Add(empty);
            return;
        }
        nextCard.Add(new ContentCover(textures, song) { Position = new Vector2(2, 8), Size = new Vector2(43) });
        var title = Look.Text(song.Title, 16, bold: true);
        title.Position = new Vector2(54, 10); title.MaxWidth = 117; title.Truncate = true;
        var artist = Look.Text(song.Artist, 13, Look.Muted);
        artist.Position = new Vector2(54, 32); artist.MaxWidth = 117; artist.Truncate = true;
        nextCard.AddRange([title, artist]);
    }

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= updateNext;
        base.Dispose(isDisposing);
    }
}

internal partial class RailLink : ClickableContainer
{
    private readonly Box shade, indicator;
    private readonly SpriteText text;
    private readonly SpriteIcon glyph;
    private bool active;

    public RailLink(string title, IconUsage icon, Action action)
    {
        Action = action;
        Masking = true; CornerRadius = 5;
        Add(shade = Look.Fill("#C7FA63"));
        Add(indicator = new Box { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Size = new Vector2(3, 20), Colour = Look.C(Look.Lime) });
        Add(glyph = Look.Icon(icon, 18, Look.Muted));
        glyph.Anchor = glyph.Origin = Anchor.CentreLeft; glyph.X = 12;
        Add(text = Look.Text(title, 17, Look.Muted, true));
        text.Anchor = text.Origin = Anchor.CentreLeft; text.X = 45;
        shade.Alpha = indicator.Alpha = 0;
    }

    public void SetActive(bool value) { active = value; style(); }
    private void style()
    {
        shade.FadeTo(active ? .13f : IsHovered ? .055f : 0, 150);
        indicator.FadeTo(active ? 1 : 0, 200);
        glyph.FadeColour(Look.C(active ? Look.Lime : IsHovered ? Look.Light : Look.Muted), 160);
        text.FadeColour(Look.C(active ? Look.Lime : IsHovered ? Look.Light : "#C4C9C8"), 160);
        text.MoveToX(IsHovered ? 48 : 45, 200, Easing.OutQuint);
    }
    protected override bool OnHover(HoverEvent e) { style(); return true; }
    protected override void OnHoverLost(HoverLostEvent e) { style(); base.OnHoverLost(e); }
}
