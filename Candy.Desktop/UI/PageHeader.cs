using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;

namespace Candy.Desktop.UI;

internal partial class PageHeader : CompositeDrawable
{
    private readonly IconControl back, forward;
    private readonly SpriteText page;
    public PageHeader(Action goBack, Action goForward, Action search)
    {
        RelativeSizeAxes = Axes.X; Height = 64;
        back = new IconControl(FontAwesome.Solid.ChevronLeft, "뒤로 (Alt+←)", goBack, 29, 13);
        forward = new IconControl(FontAwesome.Solid.ChevronRight, "앞으로 (Alt+→)", goForward, 29, 13);
        back.Position = new Vector2(22, 17);
        forward.Position = new Vector2(54, 17);
        var section = Look.Text("플레이어", 15, Look.Muted);
        section.Position = new Vector2(103, 23);
        var divider = Look.Icon(FontAwesome.Solid.ChevronRight, 9, "#727976");
        divider.Position = new Vector2(165, 27);
        page = Look.Text("", 15, Look.Light, true);
        page.Position = new Vector2(184, 23);
        AddRangeInternal([back, forward, section, divider, page, new SearchShortcut(search)
        {
            Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, X = -30,
        }]);
    }
    public void SetPage(Page current, bool canGoBack, bool canGoForward)
    {
        page.Text = current switch { Page.Discover => "둘러보기", Page.Saved => "좋아요 표시한 곡", Page.History => "최근 재생", Page.Queue => "재생 대기열", Page.Lyrics => "가사", Page.Playlists => "플레이리스트", _ => "음악 검색" };
        back.Enabled.Value = canGoBack; forward.Enabled.Value = canGoForward;
        back.Alpha = canGoBack ? 1 : .35f;
        forward.Alpha = canGoForward ? 1 : .35f;
    }

    private partial class SearchShortcut : ClickableContainer
    {
        private readonly Box bg;
        public SearchShortcut(Action action)
        {
            Action = action; Size = new Vector2(275, 34); Masking = true; CornerRadius = 17;
            BorderThickness = 1; BorderColour = Look.C("#313438");
            Add(bg = Look.Fill("#1D1F22"));
            var glass = Look.Icon(FontAwesome.Solid.Search, 13, "#9EA3A6");
            glass.Anchor = glass.Origin = Anchor.CentreLeft; glass.X = 13;
            var hint = Look.Text("YouTube Music 검색", 15, "#B7BBBD");
            hint.Anchor = hint.Origin = Anchor.CentreLeft; hint.X = 35;
            var keys = Look.Text("Ctrl  K", 12, "#B6BABB", true);
            keys.Anchor = keys.Origin = Anchor.Centre;
            AddRange([glass, hint, new Container
            {
                Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, X = -10,
                Size = new Vector2(39, 20), Masking = true, CornerRadius = 4,
                Children = [Look.Fill("#333538"), keys]
            }]);
        }
        protected override bool OnHover(HoverEvent e) { bg.FadeColour(Look.C("#303433"), 130); return true; }
        protected override void OnHoverLost(HoverLostEvent e) { bg.FadeColour(Look.C("#1D1F22"), 150); base.OnHoverLost(e); }
    }
}
