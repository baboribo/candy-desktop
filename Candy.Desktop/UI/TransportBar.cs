using Candy.Desktop.Logic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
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
    private readonly IconButton favourite, repeat, mute, web;
    private readonly VolumeSlider volume;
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

        var right = new Container { Size = new Vector2(183, 105), Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, X = -22 };
        web = command(FontAwesome.Solid.ExternalLinkAlt, "YouTube Music 플레이어 열기", session.OpenWebPlayer, 90, 7);
        mute = command(FontAwesome.Solid.VolumeUp, "음소거", toggleMute, 0, 61);
        volume = new VolumeSlider(session)
        {
            Anchor = Anchor.TopLeft, RelativeSizeAxes = Axes.None, Position = new Vector2(44, 74), Width = 125, Height = 8
        };
        right.Children =
        [
            command(FontAwesome.Solid.MicrophoneAlt, "가사", () => navigate(Page.Lyrics), 0, 7),
            command(FontAwesome.Solid.ListUl, "재생 대기열", () => navigate(Page.Queue), 45, 7),
            web, mute, volume
        ];

        InternalChildren =
        [
            Look.Fill("#231E24"),
            new Box { RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.C("#493A48") },
            source, time, favourite, repeat, right,
            new NowPlayingOverlay(session) { Anchor = Anchor.Centre, Origin = Anchor.Centre }
        ];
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
        web.Alpha = song?.IsOnline == true ? 1 : 0;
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
