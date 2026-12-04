using Candy.Desktop.Logic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osuTK;
using osuTK.Input;

namespace Candy.Desktop.UI;

public partial class TransportBar : CompositeDrawable
{
    private readonly MusicSession session;
    private readonly Container artwork = new();
    private readonly SpriteText title = Look.Text("", 20, bold: true);
    private readonly SpriteText artist = Look.Text("", 15, Look.Muted);
    private readonly SpriteText elapsed = Look.Text("0:00", 13, Look.Muted);
    private readonly SpriteText total = Look.Text("0:00", 13, Look.Muted);
    private readonly IconControl like, play, repeat, shuffle, mute, web;
    private readonly Scrubber seek, volume;
    private readonly Container timeline;
    private TextureStore textures = null!;
    private string? shownCover;
    private double previousVolume = .75;
    private int lastSecond = -1, lastDuration = -1;
    private float layoutWidth = -1;

    public TransportBar(MusicSession session, Action<Page> navigate)
    {
        this.session = session;
        Anchor = Origin = Anchor.BottomLeft;
        RelativeSizeAxes = Axes.X;
        Height = 91;

        artwork.Size = new Vector2(56);
        artwork.Anchor = artwork.Origin = Anchor.CentreLeft;
        artwork.X = 23;
        title.Position = new Vector2(94, 24);
        artist.Position = new Vector2(94, 48);
        title.Truncate = artist.Truncate = true;
        like = new IconControl(FontAwesome.Regular.Heart, "좋아요", toggleLiked, 31, 15);
        like.Anchor = like.Origin = Anchor.CentreLeft;

        play = playerButton(FontAwesome.Solid.Play, "재생 (Space)", session.TogglePlayback, 0, 42, 17, true);
        shuffle = playerButton(FontAwesome.Solid.Random, "셔플", session.ToggleShuffle, -92, 32, 15);
        repeat = playerButton(FontAwesome.Solid.RedoAlt, "한 곡 반복", session.ToggleRepeat, 92, 32, 15);

        timeline = new Container { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Y = 56, Height = 24 };
        seek = new Scrubber("재생 위치", value => session.Seek(value * session.Duration), live: false);
        seek.Anchor = seek.Origin = Anchor.Centre;
        elapsed.Anchor = elapsed.Origin = Anchor.CentreLeft;
        total.Anchor = total.Origin = Anchor.CentreRight;
        timeline.Children = [elapsed, seek, total];

        var lyrics = rightButton(FontAwesome.Solid.MicrophoneAlt, "가사", () => navigate(Page.Lyrics), 194);
        var queue = rightButton(FontAwesome.Solid.ListUl, "재생 대기열", () => navigate(Page.Queue), 158);
        web = rightButton(FontAwesome.Solid.ExternalLinkAlt, "YouTube Music 플레이어 열기", session.OpenWebPlayer, 230);
        mute = rightButton(FontAwesome.Solid.VolumeUp, "음소거", toggleMute, 115);
        volume = new Scrubber("볼륨", session.SetVolume, live: true)
        {
            Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, Position = new Vector2(-24, 0), Width = 73
        };

        InternalChildren =
        [
            Look.Fill("#191D1B"),
            new Box { RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.C("#40453E") },
            artwork, title, artist, like, timeline,
            shuffle, playerButton(FontAwesome.Solid.StepBackward, "이전 곡", session.Previous, -48, 35, 17), play,
            playerButton(FontAwesome.Solid.StepForward, "다음 곡", session.Next, 48, 35, 17), repeat,
            lyrics, queue, web, mute, volume
        ];
    }

    [BackgroundDependencyLoader]
    private void load(TextureStore store) => textures = store;

    protected override void LoadComplete()
    {
        base.LoadComplete();
        session.Changed += refresh;
        refresh();
    }

    private static IconControl playerButton(IconUsage icon, string tip, Action action, float x, int size, int glyph, bool primary = false) =>
        new(icon, tip, action, size, glyph, primary)
        {
            Anchor = Anchor.TopCentre, Origin = Anchor.Centre, Position = new Vector2(x, 32)
        };

    private static IconControl rightButton(IconUsage icon, string tip, Action action, float x) =>
        new(icon, tip, action, 32, 15)
        {
            Anchor = Anchor.CentreRight, Origin = Anchor.Centre, X = -x
        };

    private void toggleLiked()
    {
        if (session.Current is { } song) session.ToggleSaved(song);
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

    private void refresh()
    {
        var song = session.Current;
        if (shownCover != song?.Cover)
        {
            shownCover = song?.Cover;
            artwork.Clear();
            if (song != null)
                artwork.Add(new ContentCover(textures, song) { RelativeSizeAxes = Axes.Both });
        }

        title.Text = song?.Title ?? "";
        artist.Text = song?.Artist ?? "";
        var liked = song != null && session.IsSaved(song);
        like.Glyph = liked ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart;
        like.Tint = liked ? Look.Lime : Look.Muted;
        like.TooltipText = liked ? "좋아요 취소" : "좋아요";
        shuffle.Tint = session.Shuffle ? Look.Lime : Look.Muted;
        shuffle.TooltipText = session.Shuffle ? "셔플 끄기" : "셔플 켜기";
        repeat.Tint = session.Repeat ? Look.Lime : Look.Muted;
        repeat.TooltipText = session.Repeat ? "한 곡 반복 끄기" : "한 곡 반복 켜기";
        play.Glyph = session.Busy ? FontAwesome.Solid.CircleNotch : session.IsPlaying ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play;
        play.TooltipText = session.Busy ? "YouTube Music 열기" : session.IsPlaying ? "일시정지 (Space)" : "재생 (Space)";
        web.Alpha = song?.IsOnline == true ? 1 : 0;
    }

    private static string formatTime(int seconds) => seconds >= 3600
        ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
        : $"{seconds / 60}:{seconds % 60:00}";

    protected override void Update()
    {
        base.Update();
        if (layoutWidth != DrawWidth)
        {
            layoutWidth = DrawWidth;
            timeline.Width = Math.Clamp(DrawWidth * .355f, 150, 512);
            seek.Width = Math.Max(40, timeline.Width - 84);
            float room = Math.Max(16, DrawWidth / 2 - timeline.Width / 2 - 134);
            float labelWidth = Math.Clamp(room, 20, 184);
            title.MaxWidth = artist.MaxWidth = labelWidth;

        }

        like.X = 101 + Math.Min(title.MaxWidth, Math.Max(title.DrawWidth, artist.DrawWidth));
        var duration = session.Duration;
        seek.SetValue(duration > 0 ? session.Position / duration : 0);
        volume.SetValue(session.Volume);
        int second = Math.Max(0, (int)(seek.Dragging ? seek.Value * duration : session.Position));
        int length = Math.Max(0, (int)duration);
        if (lastSecond != second) { elapsed.Text = formatTime(second); lastSecond = second; }
        if (lastDuration != length) { total.Text = length == 0 ? "—" : formatTime(length); lastDuration = length; }
        var volumeLevel = session.Volume < .0001 ? 0 : session.Volume < .5 ? 1 : 2;
        if (volumeLevel != lastVolumeLevel)
        {
            lastVolumeLevel = volumeLevel;
            mute.Glyph = volumeLevel == 0 ? FontAwesome.Solid.VolumeMute : volumeLevel == 1 ? FontAwesome.Solid.VolumeDown : FontAwesome.Solid.VolumeUp;
            mute.TooltipText = volumeLevel == 0 ? "음소거 해제" : "음소거";
        }
    }

    private int lastVolumeLevel = -1;

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= refresh;
        base.Dispose(isDisposing);
    }

    private partial class Scrubber : CompositeDrawable, IHasTooltip
    {
        private readonly Box fill;
        private readonly Circle knob;
        private readonly Action<double> commit;
        private readonly bool live;
        private readonly string label;
        public bool Dragging { get; private set; }
        public double Value { get; private set; }
        public LocalisableString TooltipText => live ? $"{label} {(int)Math.Round(Value * 100)}%" : label;

        public Scrubber(string label, Action<double> commit, bool live)
        {
            this.label = label;
            this.commit = commit;
            this.live = live;
            Height = 24;
            InternalChildren =
            [
                new Box { RelativeSizeAxes = Axes.X, Height = 3, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Colour = Look.C("#4A504B") },
                fill = new Box { RelativeSizeAxes = Axes.X, Height = 3, Width = 0, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Colour = Look.C(live ? "#CCCFCA" : Look.Lime) },
                knob = new Circle { Size = new Vector2(8), Anchor = Anchor.CentreLeft, Origin = Anchor.Centre, RelativePositionAxes = Axes.X, Colour = Look.C(Look.Lime), Alpha = 0 }
            ];
        }

        public void SetValue(double value)
        {
            if (!Dragging) showValue(value);
        }

        private void showValue(double value)
        {
            Value = Math.Clamp(value, 0, 1);
            fill.Width = knob.X = (float)Value;
        }

        private void move(MouseButtonEvent e)
        {
            showValue(DrawWidth > 0 ? ToLocalSpace(e.ScreenSpaceMousePosition).X / DrawWidth : 0);
            if (live) commit(Value);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (e.Button != MouseButton.Left) return false;
            move(e);
            if (!live) commit(Value);
            return true;
        }

        protected override bool OnDragStart(DragStartEvent e)
        {
            if (e.Button != MouseButton.Left) return false;
            Dragging = true;
            knob.FadeIn(110);
            move(e);
            return true;
        }

        protected override void OnDrag(DragEvent e) => move(e);

        protected override void OnDragEnd(DragEndEvent e)
        {
            move(e);
            if (!live) commit(Value);
            Dragging = false;
            if (!IsHovered) knob.FadeOut(160);
        }

        protected override bool OnHover(HoverEvent e) { knob.FadeIn(110); return true; }
        protected override void OnHoverLost(HoverLostEvent e) { if (!Dragging) knob.FadeOut(160); base.OnHoverLost(e); }
    }
}
