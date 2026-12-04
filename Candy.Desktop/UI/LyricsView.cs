using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Candy.Desktop.Logic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Textures;
using osu.Framework.Localisation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.Containers;
using osu.Game.Overlays;
using osu.Game.Overlays.Comments;
using osuTK.Graphics;
using osuTK;

namespace Candy.Desktop.UI;

public partial class LyricsView : CompositeDrawable
{
    // OverlayHeader, OverlayTitle and HeaderButton consume the same colour dependency as in osu.Game.
    [Cached] private readonly OverlayColourProvider colourProvider = Look.Plum;
    private readonly MusicSession session;
    private readonly SpriteText title, detail, source;
    private readonly Container album, cover, readingPane, body;
    private readonly LyricsHeaderButton follow;
    private TextureStore textures = null!;
    private readonly FillFlowContainer rows;
    private readonly LyricsScroll scroll;
    private readonly List<LyricRow> lyricRows = [];
    private readonly LyricsHeaderButton retry;
    private CancellationTokenSource? request;
    private LyricsDocument? document;
    private string? video;
    private int active = -1;
    private bool following = true;

    public LyricsView(MusicSession session)
    {
        this.session = session;
        RelativeSizeAxes = Axes.Both;
        Masking = true;
        var songTitle = title = Look.Text("", 32, Look.Light, true);
        songTitle.Truncate = true;
        songTitle.RelativeSizeAxes = Axes.X;
        detail = Look.Text("", 19, Look.Muted);
        detail.Truncate = true;
        detail.RelativeSizeAxes = Axes.X;

        cover = new Container { RelativeSizeAxes = Axes.X, Masking = true, CornerRadius = 12 };
        var record = new FillFlowContainer { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical, Spacing = new Vector2(0, 8), Children = [cover, title, detail] };
        album = new Container { RelativeSizeAxes = Axes.Y, Padding = new MarginPadding { Horizontal = 24, Top = 28 },
            Child = record };
        var heading = new LyricsHeader();
        source = Look.Text("", 14, Look.Muted);
        source.Position = new Vector2(52, 65);
        follow = new LyricsHeaderButton(FontAwesome.Solid.CheckSquare, "현재 줄 따라가기", () => SetFollowing(!following));
        retry = new LyricsHeaderButton(FontAwesome.Solid.SyncAlt, "새로고침", Reload) { TooltipText = "Candy 가사를 다시 불러오기" };
        var controls = new FillFlowContainer
        {
            Anchor = Anchor.TopRight, Origin = Anchor.TopRight, AutoSizeAxes = Axes.Both,
            Position = new Vector2(-22, 63), Direction = FillDirection.Horizontal, Spacing = new Vector2(8, 0),
            Children = [follow, retry]
        };
        scroll = new LyricsScroll(() => SetFollowing(false)) { RelativeSizeAxes = Axes.Both, ScrollbarOverlapsContent = true,
            Child = rows = new FillFlowContainer { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical, Padding = new MarginPadding { Left = 14, Top = 6, Right = 17, Bottom = 38 },
                Spacing = new Vector2(0, 4) } };
        readingPane = new Container { RelativeSizeAxes = Axes.Both, Child = new Container
        {
            RelativeSizeAxes = Axes.Both, Masking = true, CornerRadius = 12,
            Children =
            [
                new Box { RelativeSizeAxes = Axes.Both, Colour = Look.Plum.Background6 },
                heading, source, controls,
                new Box { Y = 92, RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.Plum.Background3 },
                new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Top = 94, Bottom = 8 }, Child = scroll }
            ]
        } };
        InternalChild = body = new Container
        {
            RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Left = 16, Right = 24, Top = 18, Bottom = 18 },
            Children = [album, readingPane]
        };
    }

    [BackgroundDependencyLoader]
    private void Load(TextureStore store) => textures = store;

    protected override void LoadComplete()
    {
        base.LoadComplete();
        session.Changed += Changed;
        Reload();
        body.FadeInFromZero(350, Easing.OutQuint);
        body.MoveToY(8).MoveToY(0, 350, Easing.OutQuint);
    }

    private void Changed()
    {
        if (session.Current?.Id != video) Reload();
        else if (session.Current != null)
        {
            title.Text = session.Current.Title;
            detail.Text = session.Current.Artist;
        }
    }

    private void Reload()
    {
        request?.Cancel();
        request?.Dispose();
        request = null;
        var song = session.Current;
        video = song?.Id;
        title.Text = song?.Title ?? "가사";
        detail.Text = song?.Artist ?? "";
        cover.Clear();
        if (song != null) cover.Add(new ContentCover(textures, song) { RelativeSizeAxes = Axes.Both });
        source.Text = song is { IsOnline: true } ? "Candy" : "";
        active = -1;
        document = null;
        lyricRows.Clear();
        SetFollowing(true, false);
        rows.Clear();
        scroll.ScrollTo(0, false);
        follow.Hide();
        if (song == null || !song.IsOnline)
        {
            retry.Hide();
            Status(song == null ? "재생할 곡을 선택해 주세요." : "이 곡은 보컬이 없는 연주곡입니다.");
            return;
        }
        retry.Show();
        Status("Candy에서 가사를 불러오는 중…");
        request = new CancellationTokenSource();
        _ = LoadLyrics(song.Id, request.Token);
    }

    private async Task LoadLyrics(string id, CancellationToken token)
    {
        LyricsDocument? lyrics;
        string message;
        try { (lyrics, message) = await LyricsClient.Get(id, token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            lyrics = null;
            message = ex is InvalidDataException ? ex.Message : "Candy 가사를 불러올 수 없습니다. 연결을 확인한 뒤 새로고침해 주세요.";
        }
        if (token.IsCancellationRequested) return;
        Scheduler.Add(() =>
        {
            if (token.IsCancellationRequested || video != id) return;
            rows.Clear();
            if (lyrics == null) { Status(message); return; }
            document = lyrics;
            source.Text = $"Candy   ·   {lyrics.Revision}판";
            if (lyrics.CanSync) follow.Show();
            for (int i = 0; i < lyrics.Lines.Count; i++)
            {
                int index = i;
                var start = lyrics.SeekTime(i, session.Position);
                var row = new LyricRow(lyrics.Lines[i], start, start == null ? null :
                    () => { if (lyrics.SeekTime(index, session.Position) is double t) session.Seek(t); });
                lyricRows.Add(row);
                rows.Add(row);
            }
            if (lyrics.Credit.Length > 0) Status(lyrics.Credit);
        });
    }

    private void Status(string message)
    {
        var text = Look.Text(message, 20, Look.Muted);
        text.RelativeSizeAxes = Axes.X;
        text.AllowMultiline = true;
        text.Margin = new MarginPadding { Top = 28, Bottom = 15 };
        rows.Add(text);
    }

    private void SetFollowing(bool value, bool jump = true)
    {
        following = value;
        follow.Glyph = value ? FontAwesome.Solid.CheckSquare : FontAwesome.Regular.Square;
        follow.Label = value ? "현재 줄 따라가는 중" : "현재 줄로 이동";
        follow.TooltipText = value ? "자동 스크롤 끄기" : "현재 가사로 돌아가 자동 스크롤 켜기";
        if (value && jump && active >= 0) FollowActive();
    }

    protected override void Update()
    {
        base.Update();
        float width = Math.Clamp(DrawWidth * 0.285f, 200, 332);
        if (album.Width == width) return;
        album.Width = width;
        cover.Height = width - album.Padding.TotalHorizontal;
        readingPane.Padding = new MarginPadding { Left = width + 12 };
    }

    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();
        if (document is not { CanSync: true }) return;
        int index = document.Active(session.Position);
        if (active == index) return;
        if (active >= 0) lyricRows[active].SetCurrent(false);
        active = index;
        if (active < 0) return;
        lyricRows[active].SetCurrent(true);
        if (following) FollowActive();
    }

    private void FollowActive()
    {
        var row = lyricRows[active];
        double target = scroll.GetChildPosInContent(row) - Math.Max(0, (scroll.DisplayableContent - row.DrawHeight) * .38);
        scroll.ScrollTo(Math.Clamp(target, 0, scroll.ScrollableExtent));
    }

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= Changed;
        request?.Cancel();
        request?.Dispose();
        base.Dispose(isDisposing);
    }

    // Uses the original osu.Game/Overlays header layout, inset, icon metrics, and title background.
    private partial class LyricsHeader : OverlayHeader
    {
        protected override OverlayTitle CreateTitle() => new LyricsTitle();

        private partial class LyricsTitle : OverlayTitle
        {
            public LyricsTitle()
            {
                Title = "가사";
                Description = "재생 중인 곡의 가사";
                Icon = FontAwesome.Solid.MicrophoneAlt;
            }
        }
    }

    // The button frame and its 200 ms hover handling are osu.Game/Overlays/Comments/HeaderButton.
    // Layout uses the icon + caption contract of CommentsHeader.ShowDeletedButton. Actions operate on Candy state.
    private partial class LyricsHeaderButton : HeaderButton, IHasTooltip
    {
        private readonly Action invoke;
        private readonly SpriteIcon icon;
        private readonly OsuSpriteText text;
        public LocalisableString TooltipText { get; set; }
        public string Label { set => text.Text = value; }
        public IconUsage Glyph { set => icon.Icon = value; }

        public LyricsHeaderButton(IconUsage glyph, string label, Action invoke)
        {
            this.invoke = invoke;
            Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both, Direction = FillDirection.Horizontal, Spacing = new Vector2(5, 0),
                Children =
                [
                    icon = new SpriteIcon { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Size = new Vector2(10), Icon = glyph },
                    text = new OsuSpriteText { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold), Text = label }
                ]
            });
        }

        protected override bool OnClick(ClickEvent e) { invoke(); return true; }
    }

    private partial class LyricsScroll(Action manualScroll) : OsuScrollContainer
    {
        protected override void OnUserScroll(double value, bool animated = true, double? distanceDecay = null)
        {
            manualScroll();
            base.OnUserScroll(value, animated, distanceDecay);
        }

        protected override bool OnDragStart(DragStartEvent e)
        {
            bool accepted = base.OnDragStart(e);
            if (accepted) manualScroll();
            return accepted;
        }

    }

    // osu.Game/Overlays/Music/PlaylistItem uses a zero-delay hover marquee, yellow/white
    // selection tint (100 ms), and a click callback. Candy binds these to a line on the song clock.
    private partial class LyricRow : OsuHoverContainer
    {
        private readonly MarqueeContainer original;
        private readonly SpriteText? stamp;
        private readonly bool canSeek;

        // The song text keeps its independent playing selection tint while the line timestamp receives hover feedback.
        protected override IEnumerable<Drawable> EffectTargets => stamp != null ? [stamp] : [];

        public LyricRow(LyricLine line, double? at, Action? seek)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            canSeek = seek != null;
            Action = seek;
            IdleColour = Look.Plum.Light2;
            HoverColour = Look.Plum.Content1;
            if (at is { } time)
            {
                stamp = Look.Text($"{(int)time/60}:{(int)time%60:00}", 15, Look.Muted, true);
                stamp.Position = new Vector2(14, 16);
                Add(stamp);
            }
            var group = new FillFlowContainer { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical, Padding = new MarginPadding { Left = at == null ? 16 : 64, Right = 14, Vertical = 10 },
                Spacing = new Vector2(0, 2) };
            Add(group);
            void Line(string value, float size, Color4 ink, FontWeight weight = FontWeight.Regular)
            {
                group.Add(new OsuSpriteText { Text = value, Font = OsuFont.GetFont(size: size, weight: weight),
                    Colour = ink, RelativeSizeAxes = Axes.X, AllowMultiline = true });
            }
            if (line.Singer.Length > 0) Line(line.Singer, 14, Look.PinkTheme.Light1, FontWeight.Bold);
            original = new MarqueeContainer
            {
                RelativeSizeAxes = Axes.X, InitialMoveDelay = 0, AllowScrolling = false,
                CreateContent = () => new OsuSpriteText {
                    Text = line.Original.Length > 0 ? line.Original : "⋯",
                    Font = OsuFont.GetFont(size: 26, weight: FontWeight.Regular)
                }
            };
            group.Add(new Container { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Masking = true, Child = original });
            if (line.Reading.Length > 0) Line(line.Reading, 15, Look.Plum.Light3);
            if (line.Translation.Length > 0) Line(line.Translation, 18, Look.Plum.Content2);
            if (line.Background.Length > 0) Line(line.Background, 15, Look.Plum.Light3);
            TooltipText = line.Original;
        }

        [Resolved] private OsuColour colours { get; set; } = null!;

        public void SetCurrent(bool selected) =>
            original.FadeColour(selected ? colours.Yellow : Color4.White, 100);

        protected override bool OnHover(HoverEvent e)
        {
            original.AllowScrolling = true;
            base.OnHover(e);
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            original.AllowScrolling = false;
            base.OnHoverLost(e);
        }

        protected override bool OnClick(ClickEvent e) => canSeek && base.OnClick(e);
    }
}
