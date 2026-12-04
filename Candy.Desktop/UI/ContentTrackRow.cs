using System.Runtime.CompilerServices;
using Candy.Desktop.Logic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osuTK;

namespace Candy.Desktop.UI;

internal partial class ContentColumns : CompositeDrawable
{
    private readonly SpriteText genre;

    public ContentColumns()
    {
        RelativeSizeAxes = Axes.X;
        Height = 24;
        var index = Look.Text("#", 13, "#88928C", true);
        index.Position = new Vector2(8, 1);
        var title = Look.Text("트랙", 14, "#A4ACA7");
        title.Position = new Vector2(44, 0);
        genre = Look.Text("장르", 14, "#A4ACA7");
        genre.RelativePositionAxes = Axes.X;
        genre.X = .58f;
        var clock = Look.Icon(FontAwesome.Regular.Clock, 13, "#A4ACA7");
        clock.Anchor = clock.Origin = Anchor.TopRight;
        clock.Position = new Vector2(-107, 3);
        InternalChildren = [index, title, genre, clock, new Box { Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft, RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.C("#2A312D") }];
    }

    protected override void Update()
    {
        base.Update();
        genre.Alpha = DrawWidth >= 585 ? 1 : 0;
    }
}

internal partial class ContentTrackRow : ClickableContainer, IHasTooltip, IHasContextMenu
{
    private readonly Song song;
    private readonly MusicSession session;
    private readonly ContentRowAction favourite;
    private readonly Box selectedBackground, hover;
    private readonly SpriteText title, genre, artist, indexNumber;
    private readonly SpriteIcon indicator;
    private readonly Container info;
    private bool? selected, saved;
    private readonly bool queuePage;
    private readonly Action<Song> saveToPlaylist;

    public LocalisableString TooltipText => $"{song.Title} · {song.Artist}  |  우클릭으로 더 보기";
    public MenuItem[] ContextMenuItems => TrackMenu.Items(session, song, saveToPlaylist);

    public ContentTrackRow(MusicSession session, TextureStore textures, Song song, int index,
                           Action play, Action queue, bool queuePage, Action<Song> saveToPlaylist)
    {
        this.session = session;
        this.song = song;
        this.queuePage = queuePage;
        this.saveToPlaylist = saveToPlaylist;
        Action = play;
        RelativeSizeAxes = Axes.X;
        Height = 54;

        indexNumber = Look.Text($"{index + 1:00}", 14, "#86918A", true);
        indexNumber.Anchor = indexNumber.Origin = Anchor.CentreLeft;
        indexNumber.X = 8;
        indicator = Look.Icon(FontAwesome.Solid.Play, 11, "#C7FA63");
        indicator.Anchor = indicator.Origin = Anchor.CentreLeft;
        indicator.X = 10;
        title = Look.Text(song.Title, 19, bold: true);
        artist = Look.Text(song.Artist, 14, "#A6AEA9");
        title.Y = 7;
        artist.Y = 29;
        title.Truncate = artist.Truncate = true;
        genre = Look.Text(song.Genre, 15, "#A6AEA9");
        genre.Anchor = genre.Origin = Anchor.CentreLeft;
        genre.RelativePositionAxes = Axes.X;
        genre.X = .58f;
        var time = Look.Text(song.Seconds > 0 ? $"{(int)song.Seconds / 60}:{(int)song.Seconds % 60:00}" : "—", 15, "#C8CFC9");
        time.Anchor = time.Origin = Anchor.CentreRight;
        time.X = -104;
        favourite = new ContentRowAction(FontAwesome.Regular.Heart, "좋아요", () => session.ToggleSaved(song), -36);
        AddRange(
        [
            selectedBackground = new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#20291E"), Alpha = 0 },
            hover = new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#C7FA63"), Alpha = 0 },
            indexNumber, indicator,
            new ContentCover(textures, song)
            {
                Size = new Vector2(42), X = 42, Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft,
            },
            info = new Container { RelativeSizeAxes = Axes.Y, X = 96, Children = [title, artist] },
            genre, time, favourite,
            new ContentRowAction(queuePage ? FontAwesome.Solid.Times : FontAwesome.Solid.Plus,
                                 queuePage ? "대기열에서 제거" : "대기열에 추가", queue, 0),
            new Box { Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft, RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.C("#272D29") }
        ]);
    }

    public void RefreshState()
    {
        bool isSelected = !queuePage && session.Current?.Id == song.Id;
        if (selected != isSelected)
        {
            selected = isSelected;
            selectedBackground.FadeTo(isSelected ? .65f : 0, 220, Easing.OutQuint);
            title.FadeColour(Look.C(isSelected ? "#CDF883" : "#F2F3EF"), 180, Easing.OutQuint);
            indicator.Alpha = isSelected ? 1 : 0;
            indexNumber.Alpha = isSelected ? 0 : 1;
        }
        indicator.Icon = session.IsPlaying ? FontAwesome.Solid.VolumeUp : FontAwesome.Solid.Play;
        bool isSaved = session.IsSaved(song);
        if (saved != isSaved)
        {
            saved = isSaved;
            favourite.SetIcon(isSaved ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart,
                isSaved ? "#C7FA63" : "#A8B0AB", isSaved ? "좋아요 취소" : "좋아요");
        }
    }

    protected override void Update()
    {
        base.Update();
        bool wide = DrawWidth >= 585;
        genre.Alpha = wide ? 1 : 0;
        float width = Math.Max(10, (wide ? DrawWidth * .58f : DrawWidth - 150) - 105);
        info.Width = title.MaxWidth = artist.MaxWidth = width;
    }

    protected override bool OnHover(HoverEvent e)
    {
        hover.FadeTo(.055f, 100, Easing.OutQuint);
        info.MoveToX(100, 210, Easing.OutQuint);
        return true;
    }

    protected override void OnHoverLost(HoverLostEvent e)
    {
        hover.FadeOut(520, Easing.OutQuint);
        info.MoveToX(96, 380, Easing.OutQuint);
        base.OnHoverLost(e);
    }

    protected override bool OnClick(ClickEvent e)
    {
        hover.FadeTo(.20f).FadeTo(.055f, 430, Easing.OutQuint);
        return base.OnClick(e);
    }
}

internal partial class ContentRowAction : ClickableContainer, IHasTooltip
{
    private readonly SpriteIcon glyph;
    private readonly Box highlight;
    public LocalisableString TooltipText { get; private set; }

    public ContentRowAction(IconUsage icon, string hint, Action action, float x)
    {
        Action = action;
        TooltipText = hint;
        Anchor = Origin = Anchor.CentreRight;
        Size = new Vector2(34);
        X = x;
        Masking = true;
        CornerRadius = 17;
        glyph = Look.Icon(icon, 15, "#A8B0AB");
        glyph.Anchor = glyph.Origin = Anchor.Centre;
        Children =
        [
            highlight = new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#C7FA63"), Alpha = 0 },
            glyph,
        ];
    }

    public void SetIcon(IconUsage icon, string color, string hint)
    {
        glyph.Icon = icon;
        glyph.Colour = Look.C(color);
        TooltipText = hint;
    }

    protected override bool OnHover(HoverEvent e)
    {
        highlight.FadeTo(.13f, 120, Easing.OutQuint);
        return true;
    }

    protected override void OnHoverLost(HoverLostEvent e)
    {
        highlight.FadeOut(300, Easing.OutQuint);
        base.OnHoverLost(e);
    }

    protected override bool OnClick(ClickEvent e)
    {
        glyph.ScaleTo(.8f).ScaleTo(1, 230, Easing.OutBack);
        return base.OnClick(e);
    }
}

internal static class TrackMenu
{
    public static MenuItem[] Items(MusicSession session, Song song, Action<Song> saveToPlaylist) =>
    [
        new MenuItem("플레이리스트에 추가…", () => saveToPlaylist(song)),
        new MenuItem("대기열에 추가", () => session.Enqueue(song)),
        new MenuItem(session.IsSaved(song) ? "좋아요 취소" : "좋아요", () => session.ToggleSaved(song))
    ];
}

public partial class ContentCover : CompositeDrawable
{
    // The framework caches textures after loading. Share the pending read too when several
    // visible tracks use the same album cover, without one row cancelling its neighbours.
    private static readonly ConditionalWeakTable<TextureStore, Dictionary<string, Task<Texture>>> pending = new();
    private readonly TextureStore textures;
    private readonly Song song;
    private readonly Sprite image;
    private readonly CancellationTokenSource cancellation = new();

    public ContentCover(TextureStore textures, Song song)
    {
        this.textures = textures;
        this.song = song;
        Masking = true;
        CornerRadius = 3;
        var glyph = Look.Icon(FontAwesome.Solid.Music, 14, "#B7C2B0");
        glyph.Anchor = glyph.Origin = Anchor.Centre;
        image = new Sprite { RelativeSizeAxes = Axes.Both, FillMode = FillMode.Fill, Anchor = Anchor.Centre, Origin = Anchor.Centre };
        Drawable artwork = image;
        if (song.IsOnline)
        {
            image.OnLoadComplete += _ => loadRemoteArtwork();
            artwork = new DelayedLoadWrapper(image, 80);
        }
        else
            image.Texture = textures.Get(song.Cover);
        InternalChildren =
        [
            new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#344137") },
            glyph, artwork,
        ];
    }

    private void loadRemoteArtwork()
    {
        if (Uri.TryCreate(song.Cover, UriKind.Absolute, out var url) && url.Scheme == "https"
            && (url.Host.EndsWith(".ytimg.com", StringComparison.OrdinalIgnoreCase)
                || url.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase)
                || url.Host.EndsWith(".ggpht.com", StringComparison.OrdinalIgnoreCase)))
            _ = fetchArt(url.AbsoluteUri, cancellation.Token);
    }

    private async Task fetchArt(string url, CancellationToken token)
    {
        try
        {
            var requests = pending.GetOrCreateValue(textures);
            Task<Texture> request;
            lock (requests)
            {
                if (!requests.TryGetValue(url, out request!))
                {
                    request = textures.GetAsync(url, CancellationToken.None);
                    requests.Add(url, request);
                    _ = request.ContinueWith(_ => { lock (requests) requests.Remove(url); }, TaskScheduler.Default);
                }
            }
            var texture = await request.WaitAsync(token).ConfigureAwait(false);
            if (texture == null || token.IsCancellationRequested) return;
            Schedule(() =>
            {
                image.Texture = texture;
                image.FadeInFromZero(180, Easing.OutQuint);
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            osu.Framework.Logging.Logger.Log($"Artwork unavailable ({ex.GetType().Name}).", level: osu.Framework.Logging.LogLevel.Debug);
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        cancellation.Cancel();
        cancellation.Dispose();
        base.Dispose(isDisposing);
    }
}
