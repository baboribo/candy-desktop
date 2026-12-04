using Candy.Desktop.Logic;
using Candy.Online;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game.Overlays;
using osuTK;

namespace Candy.Desktop.UI;

public partial class AccountView : CompositeDrawable
{
    [Cached] private readonly OverlayColourProvider colours = Look.Plum;
    private readonly MusicSession session;
    private readonly bool service;
    private readonly Action<Page> navigate;
    private readonly Container landing = new() { RelativeSizeAxes = Axes.Both };
    private readonly SpriteText status = Look.Text("", 32, bold: true);
    private readonly SpriteText detail = Look.Text("", 18, Look.Muted);
    private readonly FillFlowContainer actions = new()
    {
        AutoSizeAxes = Axes.Both,
        Direction = FillDirection.Horizontal,
        Spacing = new Vector2(14, 0),
        Margin = new MarginPadding { Top = 14, Bottom = 3 }
    };
    private readonly SurfaceHeader header;
    private PlayerAccount? lastAccount;
    private bool panelOpen;

    public Drawable PanelSlot { get; } = new Container { RelativeSizeAxes = Axes.Both };

    public AccountView(MusicSession session, bool service, Action<Page> navigate, Action close)
    {
        this.session = session;
        this.service = service;
        this.navigate = navigate;
        RelativeSizeAxes = Axes.Both;
        Masking = true;
        status.RelativeSizeAxes = detail.RelativeSizeAxes = Axes.X;
        status.Truncate = true;
        detail.AllowMultiline = true;

        var card = new Container
        {
            Anchor = Anchor.Centre, Origin = Anchor.Centre,
            Width = 590, AutoSizeAxes = Axes.Y, Masking = true, CornerRadius = 12,
            Children =
            [
                Look.Fill("#2F2230F7"),
                new Box { RelativeSizeAxes = Axes.Y, Width = 5, Colour = Look.C(Look.Pink) },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 38, Vertical = 34 }, Spacing = new Vector2(0, 7),
                    Children = [status, detail, actions]
                }
            ]
        };
        landing.Add(card);
        header = new SurfaceHeader();
        var closeButton = new ContentButton("닫기", FontAwesome.Solid.Times, close, false)
        {
            Anchor = Anchor.TopRight, Origin = Anchor.TopRight, Position = new Vector2(-26, 12), Size = new Vector2(88, 34)
        };
        InternalChildren =
        [
            new Container
            {
                RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Top = 60 },
                Children = [landing, PanelSlot]
            },
            header,
            closeButton
        ];
        UpdateHeader();
    }

    [BackgroundDependencyLoader]
    private void load(TextureStore textures)
    {
        landing.Add(new Sprite
        {
            RelativeSizeAxes = Axes.Both, Anchor = Anchor.Centre, Origin = Anchor.Centre,
            FillMode = FillMode.Fill, Texture = textures.Get("candy-skyline"), Depth = 2
        });
        landing.Add(new Box
        {
            RelativeSizeAxes = Axes.Both, Depth = 1,
            Colour = ColourInfo.GradientVertical(Look.C("#281E2BC8"), Look.C("#241A26E8"))
        });
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        session.Changed += Refresh;
        Refresh();
        if (!service) session.RefreshAccount();
        if (!panelOpen) landing.FadeInFromZero(220, Easing.OutQuint);
    }

    public void SetPanelOpen(bool open)
    {
        if (panelOpen == open) return;
        panelOpen = open;
        if (open) landing.Hide();
        else landing.FadeInFromZero(180, Easing.OutQuint);
        UpdateHeader();
    }

    private void UpdateHeader()
    {
        var name = service ? "YouTube Music" : panelOpen
            ? (session.Account.Status == "blocked" ? "Google 로그인 안내" : "Google 로그인") : "내 계정";
        header.Set(name, service ? FontAwesome.Solid.Music : FontAwesome.Solid.UserCircle);
    }

    private void Refresh()
    {
        var account = session.Account;
        if (lastAccount == account) return;
        lastAccount = account;
        UpdateHeader();
        actions.Clear();
        if (service)
        {
            status.Text = "YouTube Music";
            detail.Text = "재생을 계속하려면 YouTube Music의 안내를 확인해 주세요.";
            AddAction("안내 열기", FontAwesome.Solid.Play, session.ShowPlayer, true);
            return;
        }
        (string title, string message) = account.Status switch
        {
            "signed-in" => (account.DisplayName ?? "YouTube Music에 로그인됨", "계정에서 좋아요 표시한 음악을 Candy에서 들을 수 있어요."),
            "guest" => ("게스트로 듣는 중", "YouTube Music 계정으로 로그인해 좋아요 표시한 음악을 불러오세요."),
            "blocked" => ("Google 로그인이 제한되었어요", "Google에서 이 앱의 로그인 요청을 거절했습니다. 게스트로 계속 음악을 들을 수 있어요."),
            _ => ("계정 상태를 확인해 주세요", "계정 상태를 다시 확인하거나 YouTube Music에 로그인하세요.")
        };
        status.Text = title;
        detail.Text = message;
        if (account.IsSignedIn)
        {
            AddAction("좋아요 표시한 음악", FontAwesome.Solid.Heart, () => navigate(Page.AccountLikes), true);
            AddAction("로그아웃", FontAwesome.Solid.SignOutAlt, session.SignOut);
        }
        else AddAction("Google 로그인", FontAwesome.Solid.SignInAlt, session.SignIn, true);
        AddAction("상태 확인", FontAwesome.Solid.SyncAlt, session.RefreshAccount);
    }

    private void AddAction(string label, IconUsage icon, Action invoke, bool primary = false) =>
        actions.Add(new ContentButton(label, icon, invoke, primary) { Size = new Vector2(primary ? 173 : 114, 40) });

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= Refresh;
        base.Dispose(isDisposing);
    }

    private partial class SurfaceHeader : OverlayHeader
    {
        protected override OverlayTitle CreateTitle() => new SurfaceTitle();
        public void Set(string label, IconUsage icon) => ((SurfaceTitle)Title).Set(label, icon);

        private partial class SurfaceTitle : OverlayTitle
        {
            public void Set(string label, IconUsage icon)
            {
                Title = label;
                Icon = icon;
            }
        }
    }
}
