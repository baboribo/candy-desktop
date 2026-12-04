using Candy.Desktop.Logic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace Candy.Desktop.UI;

public enum Page { Discover, Search, Saved, History, Queue, Lyrics, Playlists }

public partial class ContentView : CompositeDrawable
{
    public Action<Song>? SaveToPlaylist { get; set; }

    private readonly MusicSession session;
    private readonly Page page;
    private readonly Action<Page> navigate;
    private readonly List<ContentTrackRow> rows = new();
    private readonly FillFlowContainer<Drawable> body = new()
    {
        RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Vertical,
        Padding = new MarginPadding { Top = 12, Bottom = 16, Left = 30, Right = 30 },
    };
    private readonly FillFlowContainer<Drawable> results = new()
    {
        RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Vertical
    };
    private IReadOnlyList<Song> renderedSongs = Array.Empty<Song>();
    private string? renderedState;
    private SearchInput? search;
    private ContentButton? webSearch;
    private TextureStore textures = null!;
    private ContentHero? hero;
    private ContentPicks? picks;
    private bool focusRequested;

    public ContentView(MusicSession session, Page page, Action<Page> navigate)
    {
        this.session = session;
        this.page = page;
        this.navigate = navigate;
        RelativeSizeAxes = Axes.Both;
        Masking = true;
    }

    [BackgroundDependencyLoader]
    private void load(TextureStore textures)
    {
        this.textures = textures;
        InternalChild = new ContentScroll
        {
            RelativeSizeAxes = Axes.Both, ScrollbarVisible = true, ScrollbarOverlapsContent = true, Child = body,
        };
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        switch (page)
        {
            case Page.Discover:
                body.Add(hero = new ContentHero(session, textures));
                body.Add(new ContentGenres(q => { session.Search(q); navigate(Page.Search); }));
                body.Add(picks = new ContentPicks(session, textures, song => SaveToPlaylist?.Invoke(song)));
                break;
            case Page.Search:
                body.Add(pageHeader("SEARCH", "음악 검색"));
                body.Add(buildSearch());
                break;
            case Page.Saved:
                body.Add(pageHeader("LIBRARY", "좋아요 표시한 곡"));
                break;
            case Page.History:
                body.Add(pageHeader("LISTENING HISTORY", "최근 재생"));
                break;
            case Page.Queue:
                body.Add(pageHeader("PLAY QUEUE", "재생 대기열"));
                break;
        }
        body.Add(results);
        session.Changed += onSessionChanged;
        refresh();
        body.FadeInFromZero(270, Easing.OutQuint);
        body.MoveToY(12).MoveToY(0, 360, Easing.OutQuint);
    }

    private void onSessionChanged() => Scheduler.AddOnce(refresh);

    public void FocusSearch() => focusRequested = true;

    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();
        if (focusRequested && search?.IsAlive == true && body.Alpha > 0.01f)
            focusRequested = GetContainingFocusManager()?.ChangeFocus(search) != true;
    }

    private static Container pageHeader(string section, string title)
    {
        var label = Look.Text(section, 13, "#C7FA63", true);
        label.Position = new Vector2(0, 3);
        var heading = Look.Text(title, 38, bold: true);
        heading.Position = new Vector2(0, 24);
        return new Container { RelativeSizeAxes = Axes.X, Height = 86, Children = [label, heading] };
    }

    private Drawable buildSearch()
    {
        search = new SearchInput
        {
            RelativeSizeAxes = Axes.Both, FontSize = 20, PlaceholderText = "곡, 아티스트 또는 YouTube Music 곡·재생목록 링크",
            Text = session.Query, ReleaseFocusOnCommit = false,
        };
        search.OnCommit += (_, _) => submitSearch();
        var submit = new ContentButton("검색", FontAwesome.Solid.Search, submitSearch, primary: true)
        {
            Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, X = -7, Size = new Vector2(86, 38),
        };
        return new Container
        {
            RelativeSizeAxes = Axes.X, Height = 58, Masking = true, CornerRadius = 5,
            BorderColour = Look.C("#485451"), BorderThickness = 1,
            Children =
            [
                new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#1A201F") },
                new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Left = 9, Right = 100 }, Child = search },
                submit
            ]
        };
    }

    private void submitSearch()
    {
        if (search != null)
            session.Search(search.Text.Trim());
    }

    private void refresh()
    {
        if (!IsAlive || !IsLoaded) return;
        var songs = page switch
        {
            Page.Discover => session.Catalog,
            Page.Search => session.Results,
            Page.Saved => session.Saved,
            Page.History => session.History,
            _ => session.Queue,
        };
        string state = page == Page.Search ? $"{session.Query}|{session.Searching}|{session.Message}" : string.Empty;
        if (renderedState != state || !renderedSongs.SequenceEqual(songs))
        {
            renderedState = state;
            renderedSongs = songs.ToArray();
            results.Clear();
            rows.Clear();
            webSearch = null;
            if (page == Page.Search && !string.IsNullOrWhiteSpace(session.Query))
            {
                string query = session.Query;
                webSearch = new ContentButton("YouTube Music에서 열기", FontAwesome.Solid.ExternalLinkAlt,
                    () => session.SearchOnWeb(query), false)
                { Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, Size = new Vector2(190, 34) };
            }
            if (songs.Count > 0)
            {
                string title = page switch
                {
                    Page.Discover => "NIGHT DRIVE 수록곡",
                    Page.Queue => "다음 재생",
                    Page.Search => "검색 결과",
                    _ => "트랙 리스트",
                };
                results.Add(sectionTitle(title, songs.Count, webSearch));
                results.Add(new ContentColumns());
                for (int i = 0; i < songs.Count; i++)
                {
                    int index = i;
                    var song = songs[i];
                    var listAtCreation = renderedSongs;
                    var row = new ContentTrackRow(session, textures, song, i,
                        () => { if (page == Page.Queue) session.PlayQueued(index); else session.PlayAt(index, listAtCreation); },
                        () => { if (page == Page.Queue) session.RemoveQueued(index); else session.Enqueue(song); },
                        page == Page.Queue, s => SaveToPlaylist?.Invoke(s));
                    rows.Add(row);
                    results.Add(row);
                }
            }
            else
            {
                if (webSearch != null)
                    results.Add(sectionTitle("검색 결과", 0, webSearch));
                results.Add(emptyState());
            }
        }
        foreach (var row in rows)
            row.RefreshState();
        hero?.RefreshState();
        picks?.RefreshState();
    }

    private static Container sectionTitle(string title, int count, Drawable? trailing)
    {
        var heading = Look.Text(title, 25, bold: true);
        var number = Look.Text($"{count}곡", 15, "#A8B1A9", true);
        var baseline = new FillFlowContainer
        {
            Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal, Spacing = new Vector2(10, 0),
            Children = [heading, number],
        };
        number.Margin = new MarginPadding { Top = 7 };
        var line = new Container
        {
            RelativeSizeAxes = Axes.X, Height = 54, Child = baseline
        };
        if (trailing != null) line.Add(trailing);
        return line;
    }

    private Drawable emptyState()
    {
        var (icon, title, hint) = page switch
        {
            Page.Saved => (FontAwesome.Regular.Heart, "아직 좋아요 표시한 곡이 없어요", "트랙 옆의 하트를 누르면 여기에 모입니다."),
            Page.History => (FontAwesome.Regular.Clock, "최근 재생한 곡이 없어요", "음악을 재생하면 여기에서 다시 찾을 수 있습니다."),
            Page.Queue => (FontAwesome.Solid.ListUl, "대기열이 비어 있어요", "트랙 옆의 + 버튼으로 다음에 들을 곡을 추가하세요."),
            Page.Search when session.Searching => (FontAwesome.Solid.Search, "검색 중…", "YouTube Music에서 곡을 찾고 있습니다."),
            Page.Search when string.IsNullOrWhiteSpace(session.Query) => (FontAwesome.Solid.Search, "어떤 곡을 듣고 싶으세요?", "곡이나 아티스트를 입력하고 Enter를 누르세요."),
            _ => (FontAwesome.Solid.Search, "검색 결과가 없어요", string.IsNullOrWhiteSpace(session.Message) ? "다른 검색어나 YouTube Music 링크를 입력해 보세요." : session.Message),
        };
        var heading = Look.Text(title, 24, bold: true);
        var detail = Look.Text(hint, 16, "#A3ABA8");
        heading.Anchor = heading.Origin = detail.Anchor = detail.Origin = Anchor.TopCentre;
        detail.AllowMultiline = true;
        detail.MaxWidth = 400;
        var symbol = Look.Icon(icon, 25, "#C7FA63");
        symbol.Anchor = symbol.Origin = Anchor.Centre;
        var iconPanel = new Container
        {
            Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Size = new Vector2(54), Masking = true, CornerRadius = 27,
            Children = [new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#262E26") }, symbol]
        };
        var flow = new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both, Anchor = Anchor.Centre, Origin = Anchor.Centre, Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 10), Children = [iconPanel, heading, detail],
        };
        if (page is Page.Saved or Page.History or Page.Queue)
        {
            flow.Add(new ContentButton("음악 둘러보기", FontAwesome.Solid.ArrowRight, () => navigate(Page.Discover), false)
            {
                Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Size = new Vector2(154, 38), Margin = new MarginPadding { Top = 8 }
            });
        }
        return new Container { RelativeSizeAxes = Axes.X, Height = 270, Child = flow };
    }

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= onSessionChanged;
        base.Dispose(isDisposing);
    }

    private partial class ContentScroll : BasicScrollContainer
    {
        protected override ScrollbarContainer CreateScrollbar(Direction direction) => new Trackbar(direction);

        private partial class Trackbar : BasicScrollbar
        {
            public Trackbar(Direction direction) : base(direction)
            {
                Colour = Look.C("#879085");
                Child = new Container
                {
                    RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Horizontal = 2 },
                    Child = new Box { RelativeSizeAxes = Axes.Both },
                };
            }
        }
    }

    private partial class SearchInput : BasicTextBox
    {
        public SearchInput()
        {
            BackgroundFocused = BackgroundUnfocused = BackgroundCommit = Look.C("#1A201F");
        }

        protected override Drawable GetDrawableCharacter(char c) => Look.Text(c.ToString(), FontSize);

        protected override SpriteText CreatePlaceholder()
        {
            var txt = Look.Text(string.Empty, 20, "#939F99");
            txt.Anchor = txt.Origin = Anchor.CentreLeft;
            return txt;
        }
    }
}
