using Candy.Desktop.Logic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;
using osuTK;
using osuTK.Input;

namespace Candy.Desktop.UI;

public partial class TransportBar : CompositeDrawable
{
    public const float BarHeight = 145;
    private readonly MusicSession session;
    private readonly SpriteText source = Look.Text("", 16, Look.Muted, true);
    private readonly SpriteText time = Look.Text("", 26, Look.Light, true);
    private readonly IconButton favourite, repeat, mute, service;
    private readonly Container metadata, controls, media, failure;
    private readonly SpriteText errorDetail = Look.Text("", 16, Look.Light);
    private readonly NowPlayingOverlay nowPlaying;
    private readonly ContentButton accountAction;
    private readonly VolumeSlider volume;

    public Drawable MediaSlot => media;
    private double previousVolume = .75;
    private int shownPosition = -1, shownLength = -1, shownVolume = -1;

    public TransportBar(MusicSession session, Action<Page> navigate)
    {
        this.session = session;
        Anchor = Origin = Anchor.BottomLeft;
        RelativeSizeAxes = Axes.X;
        Height = BarHeight;
        source.Position = new Vector2(25, 22);
        time.Position = new Vector2(25, 46);
        favourite = command(FontAwesome.Regular.Heart, "좋아요", () =>
        {
            if (session.Current is { } song) session.ToggleSaved(song);
        }, 25, 90);
        repeat = command(FontAwesome.Solid.RedoAlt, "한 곡 반복", session.ToggleRepeat, 66, 90);

        metadata = new Container
        {
            Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Size = new Vector2(218, BarHeight),
            Children = [source, time, favourite, repeat]
        };
        controls = new Container { Size = new Vector2(183, 105), Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, X = -22 };
        service = command(FontAwesome.Solid.Expand, "Candy 안에서 YouTube Music 재생 화면 보기", () =>
        {
            navigate(Page.Service);
            session.ShowPlayer();
        }, 90, 7);
        mute = command(FontAwesome.Solid.VolumeUp, "음소거", toggleMute, 0, 61);
        volume = new VolumeSlider(session)
        {
            Anchor = Anchor.TopLeft, RelativeSizeAxes = Axes.None, Position = new Vector2(44, 74), Width = 125, Height = 8
        };
        controls.Children =
        [
            command(FontAwesome.Solid.MicrophoneAlt, "가사", () => navigate(Page.Lyrics), 0, 7),
            command(FontAwesome.Solid.ListUl, "재생 대기열", () => navigate(Page.Queue), 45, 7),
            service, mute, volume
        ];

        var connecting = Look.Text("YouTube Music 연결 중…", 17, Look.Muted);
        connecting.Anchor = connecting.Origin = Anchor.Centre;
        errorDetail.RelativeSizeAxes = Axes.X;
        errorDetail.AllowMultiline = true;
        errorDetail.Truncate = false;
        accountAction = new ContentButton("로그인", FontAwesome.Solid.User, () =>
        {
            navigate(Page.Account);
            if (session.Account.Status != "signed-in") session.SignIn();
        }, false) { Size = new Vector2(88, 35) };
        failure = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Alpha = 0,
            Children =
            [
                Look.Fill(Look.Panel),
                new Container
                {
                    RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Top = 14, Horizontal = 16, Bottom = 58 },
                    Child = new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 7),
                            Children = [Look.Text("재생할 수 없어요", 22, Look.Pink, true), errorDetail]
                        }
                    }
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft, X = 16, Y = -12,
                    AutoSizeAxes = Axes.Both, Direction = FillDirection.Horizontal, Spacing = new Vector2(8, 0),
                    Children =
                    [
                        new ContentButton("다시 재생", FontAwesome.Solid.RedoAlt, session.RetryPlayback, true) { Size = new Vector2(102, 35) },
                        accountAction
                    ]
                }
            ]
        };
        media = new Container
        {
            Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, X = 14,
            Size = new Vector2(318, 200), Alpha = 0, Masking = true,
            Children = [Look.Fill("#110F13"), connecting, failure]
        };
        nowPlaying = new NowPlayingOverlay(session) { Anchor = Anchor.Centre, Origin = Anchor.Centre };
        InternalChildren =
        [
            Look.Fill("#231E24"),
            new Box { RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.C("#493A48") },
            media, metadata, controls, nowPlaying
        ];
    }

    public void SetDockLayout(bool active, float pixelsPerUnit)
    {
        media.Alpha = active ? 1 : 0;
        if (active)
        {
            // WebView2 receives client pixels. Leave a full 200px for the provider at small window scales.
            float slotHeight = Math.Max(192, MathF.Ceiling(202 / Math.Max(.25f, pixelsPerUnit)));
            float slotWidth = Math.Max(slotHeight, Math.Min(DrawWidth * .34f, slotHeight * 16 / 9));
            media.Size = new Vector2(slotWidth, slotHeight);
            Height = slotHeight + 24;
            metadata.Anchor = metadata.Origin = Anchor.CentreRight;
            metadata.Position = new Vector2(-12, -42);
            controls.Y = 50;
            float left = media.X + slotWidth + 12, right = 222;
            nowPlaying.X = (left - right) / 2;
            nowPlaying.Scale = new Vector2(Math.Clamp((DrawWidth - left - right) / nowPlaying.Width, .45f, 1));
        }
        else
        {
            Height = BarHeight;
            metadata.Anchor = metadata.Origin = Anchor.CentreLeft;
            metadata.Position = Vector2.Zero;
            controls.Y = nowPlaying.X = 0;
            nowPlaying.Scale = Vector2.One;
        }
    }

    private static IconButton command(IconUsage glyph, string tip, Action action, float x, float y) =>
        new() { Icon = glyph, TooltipText = tip, Action = action, Position = new Vector2(x, y), Size = new Vector2(33) };

    protected override void LoadComplete()
    {
        base.LoadComplete();
        session.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        var song = session.Current;
        source.Text = song?.IsOnline == true ? "YouTube Music" : "Candy 오리지널";
        bool liked = song != null && session.IsSaved(song);
        favourite.Icon = liked ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart;
        favourite.IconColour = Look.C(liked ? Look.Pink : Look.Light);
        favourite.TooltipText = liked ? "좋아요 취소" : "좋아요";
        repeat.IconColour = Look.C(session.Repeat ? "#FFCC22" : Look.Light);
        repeat.TooltipText = session.Repeat ? "한 곡 반복 끄기" : "한 곡 반복 켜기";
        service.Alpha = song?.IsOnline == true ? 1 : 0;
        accountAction.UpdateLabel(session.Account.Status == "signed-in" ? "내 계정" : "로그인", FontAwesome.Solid.User);
        errorDetail.Text = session.PlaybackError ?? "";
        failure.Alpha = string.IsNullOrWhiteSpace(session.PlaybackError) ? 0 : 1;
    }

    private void toggleMute()
    {
        if (session.Volume > .0001)
        {
            previousVolume = session.Volume;
            session.SetVolume(0);
        }
        else session.SetVolume(previousVolume);
    }

    private static string formatTime(int seconds) => seconds >= 3600
        ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
        : $"{seconds / 60}:{seconds % 60:00}";

    protected override void Update()
    {
        base.Update();
        int position = Math.Max(0, (int)session.Position);
        int duration = Math.Max(0, (int)session.Duration);
        if (position != shownPosition || duration != shownLength)
        {
            shownPosition = position;
            shownLength = duration;
            time.Text = $"{formatTime(position)}  /  {(duration == 0 ? "—" : formatTime(duration))}";
        }
        if (!volume.Seeking) volume.CurrentTime = session.Volume;
        int level = session.Volume < .0001 ? 0 : session.Volume < .5 ? 1 : 2;
        if (shownVolume == level) return;
        shownVolume = level;
        mute.Icon = level == 0 ? FontAwesome.Solid.VolumeMute : level == 1 ? FontAwesome.Solid.VolumeDown : FontAwesome.Solid.VolumeUp;
        mute.TooltipText = level == 0 ? "음소거 해제" : "음소거";
    }

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= Refresh;
        base.Dispose(isDisposing);
    }

    private partial class VolumeSlider : ProgressBar, IHasTooltip
    {
        private readonly MusicSession session;
        public LocalisableString TooltipText => $"볼륨 {(int)Math.Round(session.Volume * 100)}%";
        public VolumeSlider(MusicSession session) : base(true)
        {
            this.session = session;
            CurrentNumber.MinValue = 0; EndTime = 1;
            BackgroundColour = Look.C("#654F60");
            FillColour = Look.C(Look.Pink);
            OnSeek = session.SetVolume;
            OnCommit = session.SetVolume;
            KeyboardStep = .05f;
        }

        // The toolbar music button in lazer adjusts volume from the wheel and ↑/↓.
        protected override bool OnScroll(ScrollEvent e)
        {
            session.SetVolume(session.Volume + e.ScrollDelta.Y * (e.IsPrecise ? .012 : .05));
            return true;
        }
        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (!IsHovered || e.Key is not (Key.Up or Key.Down)) return base.OnKeyDown(e);
            session.SetVolume(session.Volume + (e.Key == Key.Up ? .05 : -.05));
            return true;
        }
        protected override bool OnHover(HoverEvent e) { this.ResizeHeightTo(13, 500, Easing.OutQuint); return base.OnHover(e); }
        protected override void OnHoverLost(HoverLostEvent e) { this.ResizeHeightTo(8, 500, Easing.OutQuint); base.OnHoverLost(e); }
    }
}

internal partial class ClippedMarquee : MarqueeContainer
{
    public ClippedMarquee() => Masking = true;
}
