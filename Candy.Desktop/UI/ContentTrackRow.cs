using System.Runtime.CompilerServices;
using Candy.Desktop.Logic;
using osu.Framework.Allocation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.Carousel;
using osu.Game.Graphics.Containers;
using osu.Game.Screens.Select;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osuTK;

namespace Candy.Desktop.UI;

// Candy music adapter for ppy/osu's PanelBeatmapSet. The checked-in base implements
// the visible chevron, rounded panel, inset content, selection, hover and activation.
internal partial class ContentTrackRow : PanelBeatmapSet, IHasTooltip
{
    private readonly MusicSession session;
    private readonly TextureStore textures;
    private readonly Action choose;
    private readonly Action<Song> saveToPlaylist;
    private readonly OsuScrollContainer viewport;
    private readonly Action queue;
    private readonly bool queuePage;
    private SpriteText title = null!, artist = null!;
    private Container actions = null!;
    private ContentRowAction favourite = null!;
    private int lastBeat = -1;
    public string Group { get; init; } = string.Empty;
    public bool GroupVisible { get; private set; } = true;
    public void SetGroupVisibility(bool visible)
    {
        GroupVisible = visible;
        if (visible) this.Show();
        else this.Hide();
    }

    protected override void PrepareForUse()
    {
        base.PrepareForUse();
        if (!GroupVisible) this.Hide();
    }

    public Song Song { get; }
    public Action Play { get; }
    public LocalisableString TooltipText => Selected.Value ? "다시 클릭하면 재생 · 우클릭으로 더 보기" : "클릭해 선택 · ▶ 바로 재생 · 우클릭으로 더 보기";
    public override MenuItem[] ContextMenuItems => TrackMenu.Items(session, Song, saveToPlaylist);

    public ContentTrackRow(MusicSession session, TextureStore textures, Song song, Action choose, Action play,
        Action queue, bool queuePage, Action<Song> saveToPlaylist, OsuScrollContainer viewport)
    {
        this.session = session;
        this.textures = textures;
        this.choose = choose;
        this.queue = queue;
        this.queuePage = queuePage;
        this.saveToPlaylist = saveToPlaylist;
        this.viewport = viewport;
        Song = song;
        Item = new CarouselItem(song) { DrawHeight = HEIGHT, CarouselInputLenienceAbove = 1.5f, CarouselInputLenienceBelow = 1.5f };
        // The carousel model in Candy contains standalone songs. Expanding one shows its detail wedge.
        Selected.BindValueChanged(s => Expanded.Value = s.NewValue);
        Margin = new MarginPadding { Vertical = 1.5f };
        Play = () => { Activated(); play(); };
    }

    protected override void ActivateItem()
    {
        if (Selected.Value) Play();
        else choose();
    }

    protected override Drawable CreateBackgroundArt() =>
        new ContentCover(textures, Song, backdrop: true) { RelativeSizeAxes = Axes.Both };

    protected override SpriteText CreateTitle() => title = new TruncatingSpriteText
    {
        Text = Song.Title,
        Font = OsuFont.Style.Heading1.With(typeface: Typeface.TorusAlternate),
        ShowTooltip = false,
    };
    protected override SpriteText CreateArtist() => artist = new TruncatingSpriteText
    {
        Text = Song.Artist,
        Font = OsuFont.Style.Body.With(weight: FontWeight.SemiBold),
        ShowTooltip = false,
    };

    private static SpriteText label(string text, float size, bool bold)
    {
        return new TruncatingSpriteText
        {
            Text = text,
            Font = OsuFont.GetFont(size: size, weight: bold ? FontWeight.Bold : FontWeight.Regular),
            ShowTooltip = false
        };
    }

    protected override Drawable CreateMetadata()
    {
        // The source/status pill occupies the same slot as BeatmapSetOnlineStatusPill.
        var pill = new SourcePill
        {
            TextSize = OsuFont.Style.Caption2.Size,
            TextPadding = new MarginPadding { Horizontal = 4, Bottom = 1 },
            Margin = new MarginPadding { Right = 5 }
        };
        pill.SetSource(Song.IsOnline);
        var genre = label(Song.Genre == "YouTube Music" ? string.Empty : Song.Genre, 13, false);
        genre.Alpha = .9f;
        return new FillFlowContainer
        {
            Direction = FillDirection.Horizontal,
            AutoSizeAxes = Axes.Both,
            Margin = new MarginPadding { Top = 2 },
            Children = [pill, genre]
        };
    }

    [BackgroundDependencyLoader]
    private void load()
    {
        var time = label(Song.Seconds > 0 ? $"{(int)Song.Seconds / 60}:{(int)Song.Seconds % 60:00}" : "—", 14, true);
        time.Anchor = time.Origin = Anchor.CentreLeft;
        time.X = 4;
        favourite = new ContentRowAction(FontAwesome.Regular.Heart, "좋아요", () => session.ToggleSaved(Song), -38);
        actions = new Container
        {
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            Size = new Vector2(143, 34),
            Masking = true,
            CornerRadius = 17,
            Children =
            [
                Look.Fill("#10151AB3"),
                time,
                new ContentRowAction(FontAwesome.Solid.Play, "바로 재생", Play, -72),
                favourite,
                new ContentRowAction(queuePage ? FontAwesome.Solid.Times : FontAwesome.Solid.Plus,
                    queuePage ? "대기열에서 제거" : "대기열에 추가", queue, -3)
            ]
        };
        TopLevelContent.Add(actions);
        refreshFavourite();
    }

    public void RefreshState(bool isSelected, bool keyboardSelected)
    {
        Selected.Value = isSelected;
        KeyboardSelected.Value = isSelected && keyboardSelected;
        if (favourite != null) refreshFavourite();
    }

    private void refreshFavourite()
    {
        bool saved = session.IsSaved(Song);
        favourite.SetIcon(saved ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart,
            saved ? "#FF99C2" : "#FFFFFF", saved ? "좋아요 취소" : "좋아요");
    }

    protected override void Update()
    {
        base.Update();
        float offset = CarouselGeometry.GetPanelXOffset(viewport, this);
        TopLevelContent.OriginPosition = new Vector2(-offset, 0);
        actions.X = -TopLevelContent.X - offset - 10;
        float available = Math.Max(15, TopLevelContent.DrawWidth + actions.X - actions.DrawWidth - 45);
        title.MaxWidth = artist.MaxWidth = available;

        // The supplied originals have known tempo. Drive the actual Panel.PulsatingBox
        // from the transport clock, including its upstream 40ms early beat activation.
        if (!Selected.Value || !session.IsPlaying || session.Current?.Id != Song.Id) { lastBeat = -1; return; }
        int bpm = Song.Id switch { "night-drive" => 100, "chrome-bloom" => 170, "soft-focus" => 86, "afterimage" => 122, _ => 0 };
        if (bpm == 0) return;
        int beat = (int)((session.Position + .04) * bpm / 60);
        if (beat == lastBeat) return;
        lastBeat = beat;
        Pulse(beat, 60000d / bpm);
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
        glyph = Look.Icon(icon, 15, "#DBCBD9");
        glyph.Anchor = glyph.Origin = Anchor.Centre;
        Children =
        [
            highlight = new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#FF83B8"), Alpha = 0 },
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

    public ContentCover(TextureStore textures, Song song, bool backdrop = false)
    {
        this.textures = textures;
        this.song = song;
        Masking = true;
        CornerRadius = 3;
        var glyph = Look.Icon(FontAwesome.Solid.Music, 14, "#CDB5C7");
        glyph.Anchor = glyph.Origin = Anchor.Centre;
        glyph.RelativeSizeAxes = Axes.Both;
        glyph.Size = new Vector2(.28f);
        glyph.Alpha = backdrop ? 0 : 1;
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
            new Box { RelativeSizeAxes = Axes.Both, Colour = ColourInfo.GradientVertical(Look.C("#764D6B"),Look.C("#392D43")), Alpha = backdrop ? 0 : 1 },
            glyph, artwork,
        ];
    }

    private void loadRemoteArtwork()
    {
        if (Uri.TryCreate(song.Cover, UriKind.Absolute, out var url) && url.Scheme == "https"
            && (url.Host.EndsWith(".ytimg.com", StringComparison.OrdinalIgnoreCase)
                || url.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase)
                || url.Host.EndsWith(".ggpht.com", StringComparison.OrdinalIgnoreCase)))
        {
            string artwork = url.AbsoluteUri;
            if (url.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase))
                artwork = artwork.Replace("=w120-h120-", "=w512-h512-", StringComparison.Ordinal);
            _ = fetchArt(artwork, cancellation.Token);
        }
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
