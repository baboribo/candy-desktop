using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Candy.Desktop.Logic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osuTK;

namespace Candy.Desktop.UI;

public partial class LyricsView : CompositeDrawable
{
    private readonly MusicSession session;
    private readonly SpriteText title, detail;
    private readonly FillFlowContainer rows;
    private readonly BasicScrollContainer scroll;
    private readonly List<LyricRow> lyricRows = [];
    private readonly IconControl follow, retry;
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
        var label = Look.Text("CANDY LYRICS", 13, Look.Lime, true);
        label.Position = new Vector2(30, 14);
        title = Look.Text("가사", 35, bold: true);
        title.Truncate = true;
        title.RelativeSizeAxes = Axes.X;
        detail = Look.Text("", 15, Look.Muted);
        detail.Position = new Vector2(30,74);
        follow = new IconControl(FontAwesome.Solid.Crosshairs, "현재 가사 따라가기", ToggleFollow)
        { Origin = Anchor.TopRight, Anchor = Anchor.TopRight, Position = new Vector2(-75,34) };
        retry = new IconControl(FontAwesome.Solid.SyncAlt, "가사 새로고침", Reload)
        { Origin = Anchor.TopRight, Anchor = Anchor.TopRight, Position = new Vector2(-30,34) };
        InternalChildren =
        [
            label,
            new Container { RelativeSizeAxes = Axes.X, Height = 46, Y = 32,
                Padding = new MarginPadding { Left = 30, Right = 125 }, Child = title },
            detail, follow, retry,
            new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Left = 30, Top = 104, Right = 30, Bottom = 12 },
                Child = scroll = new BasicScrollContainer { RelativeSizeAxes = Axes.Both, ScrollbarOverlapsContent = true,
                    Child = rows = new FillFlowContainer { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical, Padding = new MarginPadding { Right = 12, Bottom = 48 }, Spacing = new Vector2(0, 6) } } }
        ];
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        session.Changed += Changed;
        Reload();
    }

    private void Changed()
    {
        if (session.Current?.Id != video) Reload();
        else if (session.Current != null) title.Text = session.Current.Title;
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
        active = -1;
        document = null;
        lyricRows.Clear();
        following = true;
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
            detail.Text = $"{session.Current?.Artist}   ·   Candy {lyrics.Revision}판";
            if (lyrics.CanSync) { follow.Show(); follow.Tint = Look.Lime; }
            for (int i = 0; i < lyrics.Lines.Count; i++)
            {
                int index = i;
                var row = new LyricRow(lyrics.Lines[i], lyrics.SeekTime(i, session.Position) == null ? null :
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

    private void ToggleFollow()
    {
        following = !following;
        follow.Tint = following ? Look.Lime : Look.Muted;
        if (following && active >= 0) FollowActive();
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

    private partial class LyricRow : ClickableContainer
    {
        private readonly Box highlight;
        private readonly SpriteText original;
        private readonly bool canSeek;

        public LyricRow(LyricLine line, Action? seek)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Masking = true;
            CornerRadius = 4;
            canSeek = seek != null;
            Action = seek;
            Add(highlight = Look.Fill("#222A20"));
            highlight.Alpha = 0;
            var group = new FillFlowContainer { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical, Padding = new MarginPadding { Horizontal = 15, Vertical = 10 },
                Spacing = new Vector2(0,2) };
            Add(group);
            SpriteText Line(string value, float size, string ink, bool bold = false)
            {
                var t = Look.Text(value, size, ink, bold);
                t.RelativeSizeAxes = Axes.X;
                t.AllowMultiline = true;
                group.Add(t);
                return t;
            }
            if (line.Singer.Length > 0) Line(line.Singer, 15, Look.Lime, true);
            original = Line(line.Original.Length > 0 ? line.Original : "⋯", 29, Look.Light, true);
            if (line.Reading.Length > 0) Line(line.Reading, 17, "#BAC5B1");
            if (line.Translation.Length > 0) Line(line.Translation,19,Look.Muted);
            if (line.Background.Length > 0) Line(line.Background,16,Look.Muted);
        }

        public void SetCurrent(bool selected)
        {
            highlight.FadeTo(selected ? 1f : 0f, 200, Easing.OutQuint);
            original.FadeColour(Look.C(selected ? Look.Lime : Look.Light), 220, Easing.OutQuint);
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (canSeek) original.MoveToX(3, 140, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            if (canSeek) original.MoveToX(0, 140, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }
}
