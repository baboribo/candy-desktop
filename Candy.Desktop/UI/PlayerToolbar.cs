using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Input.Bindings;
using osu.Game.Overlays.Toolbar;
using osuTK;

namespace Candy.Desktop.UI;

/// <summary>The lazer toolbar populated with Candy's music destinations.</summary>
internal partial class PlayerToolbar(Action<Page> navigate, Action goBack, Action goForward) : Toolbar
{
    public const float BarHeight = HEIGHT;
    private readonly Dictionary<Page, Destination> pages = [];
    private Destination back = null!, forward = null!;

    [BackgroundDependencyLoader]
    private void load(TextureStore textures)
    {
        var brand = new Destination("Candy", "음악 선택", () => navigate(Page.Discover), width: 105);
        brand.SetIcon(new Sprite { Texture = textures.Get("candy-mark"), Size = new Vector2(32) });
        brand.AddLabel("Candy");
        back = new Destination("뒤로", "이전 화면", goBack, shortcut: GlobalAction.Back);
        back.SetIcon(FontAwesome.Solid.ChevronLeft);
        forward = new Destination("앞으로", "다음 화면", goForward, shortcut: GlobalAction.Forward);
        forward.SetIcon(FontAwesome.Solid.ChevronRight);

        Destination page(Page page, string name, string description, IconUsage icon, float width, bool label = false)
        {
            Destination button = page is Page.Queue or Page.Lyrics or Page.Account
                ? new RightDestination(name, description, () => navigate(page), width)
                : new Destination(name, description, () => navigate(page), width,
                    page == Page.Search ? GlobalAction.Search : null);
            button.SetIcon(icon);
            if (label) button.AddLabel(name);
            return pages[page] = button;
        }

        var left = group(Anchor.TopLeft,
            brand, back, forward,
            page(Page.Discover, "곡 선택", "곡을 고르고 재생", FontAwesome.Solid.CompactDisc, 104, true),
            page(Page.Saved, "좋아요", "좋아요 표시한 곡", FontAwesome.Solid.Heart, 98, true),
            page(Page.Playlists, "플레이리스트", "내 플레이리스트", FontAwesome.Solid.LayerGroup, 140, true),
            page(Page.History, "최근 재생", "최근에 들은 곡", FontAwesome.Solid.History, 116, true));
        var right = group(Anchor.TopRight,
            page(Page.Search, "음악 검색", "YouTube Music에서 검색", FontAwesome.Solid.Search, 118, true),
            page(Page.Queue, "재생 대기열", "다음에 재생할 곡", FontAwesome.Solid.ListOl, HEIGHT),
            page(Page.Lyrics, "가사", "현재 곡의 동기화 가사", FontAwesome.Solid.MicrophoneAlt, HEIGHT),
            page(Page.Account, "로그인", "YouTube Music 계정 · Ctrl+Shift+A", FontAwesome.Solid.UserCircle, 108, true),
            new Container
            {
                Width = HEIGHT + 8, RelativeSizeAxes = Axes.Y,
                Child = new AnalogClockDisplay { Anchor = Anchor.Centre, Origin = Anchor.Centre }
            });
        InstallToolbar(new Container { RelativeSizeAxes = Axes.Both, Children = [left, right] });
    }

    private static FillFlowContainer group(Anchor anchor, params Drawable[] buttons) => new()
    {
        Anchor = anchor, Origin = anchor, Direction = FillDirection.Horizontal, RelativeSizeAxes = Axes.Y,
        AutoSizeAxes = Axes.X, Children = buttons
    };

    public void SetPage(Page page, bool canGoBack, bool canGoForward)
    {
        foreach (var (target, button) in pages) button.Active = target == page || (target == Page.Account && page == Page.AccountLikes);
        back.Enabled.Value = canGoBack;
        forward.Enabled.Value = canGoForward;
        back.FadeTo(canGoBack ? 1 : .3f, 150);
        forward.FadeTo(canGoForward ? 1 : .3f, 150);
    }

    public void SetAccount(bool signedIn)
    {
        if (pages.TryGetValue(Page.Account, out var account))
            account.SetLabel(signedIn ? "내 계정" : "로그인");
    }

    private partial class Destination : ToolbarButton
    {
        private readonly Box state;
        private OsuSpriteText? label;
        public bool Active { set => state.FadeTo(value ? 1 : 0, 200, Easing.OutQuint); }

        public Destination(string name, string description, Action action, float width = HEIGHT,
                           GlobalAction? shortcut = null)
        {
            Action = action;
            Hotkey = shortcut;
            TooltipMain = name;
            TooltipSub = description;
            ButtonContent.Width = width;
            Flow.Padding = new MarginPadding();
            Flow.Anchor = Flow.Origin = Anchor.Centre;
            state = new Box
            {
                RelativeSizeAxes = Axes.Both, Depth = float.MaxValue, Alpha = 0,
                Blending = BlendingParameters.Additive
            };
            BackgroundContent.Add(state);
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours) => state.Colour = colours.Carmine.Opacity(180);

        public void AddLabel(string text)
        {
            Flow.Spacing = new Vector2(7, 0);
            Flow.Add(label = new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Text = text, Font = OsuFont.Style.Body
            });
        }

        public void SetLabel(string text)
        {
            TooltipMain = text;
            if (label != null) label.Text = text;
        }
    }

    private partial class RightDestination(string name, string description, Action action, float width)
        : Destination(name, description, action, width)
    {
        protected override Anchor TooltipAnchor => Anchor.TopRight;
    }
}
