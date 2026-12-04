using System.Runtime.CompilerServices;
using Candy.Desktop.Logic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Colour;
using osu.Framework.Input.Events;
using osu.Game.Graphics.Containers;
using osu.Game.Screens.Select;
using osuTK.Input;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace Candy.Desktop.UI;

public enum Page { Discover, Search, Saved, History, Queue, Lyrics, Playlists, Account, Service, AccountLikes }

public partial class ContentView : CompositeDrawable
{
    public Action<Song>? SaveToPlaylist { get; set; }

    private readonly MusicSession session;
    private readonly Page page;
    private readonly Action<Page> navigate;
    private readonly List<ContentTrackRow> rows = new();
    private static readonly ConditionalWeakTable<MusicSession, HashSet<(Page, string)>> groupPreferences = new();
    private readonly HashSet<(Page, string)> collapsedGroups;
    private readonly FillFlowContainer<Drawable> body = new()
    {
        RelativeSizeAxes = Axes.X,
        AutoSizeAxes = Axes.Y,
        Direction = FillDirection.Vertical,
        Padding = new MarginPadding { Top = 3, Bottom = 12, Left = 7, Right = 20 },
    };
    private readonly FillFlowContainer<Drawable> results = new()
    {
        RelativeSizeAxes = Axes.X,
        AutoSizeAxes = Axes.Y,
        Direction = FillDirection.Vertical
    };
    private IReadOnlyList<Song> renderedSongs = Array.Empty<Song>();
    private string? renderedState;
    private SearchInput? search;
    private string shownQuery = "";
    private bool checkedAccountLikes;
    private TextureStore textures = null!;
    private ContentHero? hero;
    private readonly OsuScrollContainer scroll = new() { RelativeSizeAxes = Axes.Both, ScrollbarOverlapsContent = true };
    private int selectedIndex = -1;
    private bool keyboardSelected;
    private string? observedCurrent;
    private (string? SongId, int Index, double Scroll)? restore;
    public (string? SongId, int Index, double Scroll) NavigationPosition => (selectedSong()?.Id, selectedIndex, scroll.Current);
    public void RestoreNavigationPosition(string? songId, int index, double scroll) => restore = (songId, index, scroll);
    private bool focusRequested;

    public ContentView(MusicSession session, Page page, Action<Page> navigate)
    {
        this.session = session;
        this.page = page;
        this.navigate = navigate;
        collapsedGroups = groupPreferences.GetOrCreateValue(session);
        RelativeSizeAxes = Axes.Both;
        Masking = true;
    }

    [BackgroundDependencyLoader]
    private void load(TextureStore textures)
    {
        this.textures = textures;
        InternalChild = hero = new ContentHero(session, textures, toggleSelected, term => { session.Search(term); navigate(Page.Search); });

        var pane = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Width = .53f,
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
        };
        var foreground = new Container
        {
            RelativeSizeAxes = Axes.Both, Anchor = Anchor.Centre, Origin = Anchor.Centre,
            Children = [hero.TitlePanel, pane]
        };
        AddInternal(new osu.Game.Screens.Select.BackgroundReveal(foreground) { RelativeSizeAxes = Axes.Both, Width = .47f });
        AddInternal(foreground);
        pane.Add(new Box
        {
            RelativeSizeAxes = Axes.Both,
            Colour = ColourInfo.GradientHorizontal(Look.C("#281D2A86"), Look.C("#221923EF"))
        });
        var title = page switch
        {
            Page.Discover => "음악 선택",
            Page.Search => "음악 검색",
            Page.Queue => "재생 대기열",
            Page.Saved => "좋아요 표시한 곡",
            Page.AccountLikes => "YouTube Music 좋아요",
            _ => "최근 재생"
        };
        var heading = Look.Text(title, 30, "#FFF7FC", true);
        heading.Position = new Vector2(25, 12);
        var shortcutIcons = new[]
        {
            Look.Icon(FontAwesome.Solid.ArrowUp, 10, "#D6BFD0"),
            Look.Icon(FontAwesome.Solid.ArrowDown, 10, "#D6BFD0")
        };
        var keyHint = new FillFlowContainer
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopRight,
            Position = new Vector2(-24, 25),
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(4, 0)
        };
        foreach (var icon in shortcutIcons)
        {
            icon.Anchor = icon.Origin = Anchor.CentreLeft;
            keyHint.Add(icon);
        }
        var hint = Look.Text("선택    Enter  재생", 14, "#DEC9D9", true);
        hint.Anchor = hint.Origin = Anchor.CentreLeft;
        keyHint.Add(hint);
        bool hasFilter = page == Page.Discover || page == Page.Search;
        float headerHeight = hasFilter ? 100 : 55;
        var header = new Container { RelativeSizeAxes = Axes.X, Height = headerHeight };
        header.Add(new Container
        {
            RelativeSizeAxes = Axes.Both,
            Width = 1.12f,
            X = 6,
            Y = -5,
            Masking = true,
            CornerRadius = 13,
            Shear = new Vector2(.2f, 0),
            Child = Look.Fill("#322535F0"),
        });
        header.AddRange([heading, keyHint]);
        if (page == Page.Discover)
            header.Add(new ContentGenres(q => { session.Search(q); navigate(Page.Search); })
            { Position = new Vector2(25, 55) });
        if (page == Page.Search)
            header.Add(new Container
            {
                Y = 50,
                RelativeSizeAxes = Axes.X,
                Height = 42,
                Padding = new MarginPadding { Left = 24, Right = 17 },
                Child = buildSearch()
            });
        pane.Add(new Container
        {
            RelativeSizeAxes = Axes.Both,
            Padding = new MarginPadding { Top = headerHeight + 2 },
            Child = scroll
        });
        scroll.Add(body);
        pane.Add(header);
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        body.Add(results);
        session.Changed += onSessionChanged;
        if (page == Page.AccountLikes && !session.Account.IsSignedIn) session.RefreshAccount();
        refresh();
        body.FadeInFromZero(260, Easing.OutQuint);
        body.MoveToX(36).MoveToX(0, 400, Easing.OutQuint);
    }

    private void onSessionChanged()
    {
        // Wedge title/artist links can submit a different query while this screen is already open.
        if (search != null && shownQuery != session.Query)
            search.Text = shownQuery = session.Query;
        Scheduler.AddOnce(refresh);
    }
    public void FocusSearch() => focusRequested = true;
    private Song? selectedSong() => (uint)selectedIndex < rows.Count ? rows[selectedIndex].Song : session.Current;

    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();
        if (focusRequested && search?.IsAlive == true)
            focusRequested = GetContainingFocusManager()?.ChangeFocus(search) != true;
        if (restore is { } state && body.IsLoaded && (rows.Count == 0 || rows[^1].IsLoaded))
        {
            int index = (uint)state.Index < rows.Count && rows[state.Index].Song.Id == state.SongId
                ? state.Index : rows.FindIndex(row => row.Song.Id == state.SongId);
            if (index >= 0) select(index);
            scroll.ScrollTo(Math.Clamp(state.Scroll, 0, scroll.ScrollableExtent), false);
            restore = null;
        }
    }

    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (GetContainingInputManager()?.FocusedDrawable != null || e.ControlPressed || e.AltPressed || rows.Count == 0)
            return base.OnKeyDown(e);
        if (e.Key is Key.Up or Key.Down)
        {
            int step = e.Key == Key.Down ? 1 : -1;
            int next = selectedIndex + step;
            while ((uint)next < rows.Count && !rows[next].GroupVisible) next += step;
            if ((uint)next >= rows.Count) return true;
            keyboardSelected = true;
            select(next);
            scroll.ScrollIntoView(rows[next], extraScroll: 5);
            return true;
        }
        if (e.Key is Key.Enter or Key.KeypadEnter && !e.Repeat)
        {
            if ((uint)selectedIndex < rows.Count && rows[selectedIndex].GroupVisible) rows[selectedIndex].Play();
            return true;
        }
        return base.OnKeyDown(e);
    }

    private void toggleSelected()
    {
        bool pendingTrack = page == Page.Queue && (uint)selectedIndex < rows.Count;
        if (!pendingTrack && selectedSong()?.Id == session.Current?.Id) session.TogglePlayback();
        else if ((uint)selectedIndex < rows.Count) rows[selectedIndex].Play();
    }

    private void select(int index)
    {
        selectedIndex = index;
        for (int i = 0; i < rows.Count; i++) rows[i].RefreshState(i == index, keyboardSelected);
        hero?.ShowSong(selectedSong(), page == Page.Queue && selectedIndex >= 0);
    }

    private Drawable buildSearch()
    {
        search = new SearchInput
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            PlaceholderText = "곡, 아티스트 또는 YouTube Music 링크",
            Text = shownQuery = session.Query,
            ReleaseFocusOnCommit = true,
        };
        search.OnCommit += (_, _) => submitSearch();
        // BasicSearchTextBox draws its own magnifier. Make the same glyph a mouse-submit target.
        var submit = new ClickableContainer {
            Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight,
            Width = 35, RelativeSizeAxes = Axes.Y, Action = submitSearch
        };
        return new Container
        {
            RelativeSizeAxes = Axes.Both,
            Children = [search, submit]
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
        if (page == Page.AccountLikes)
        {
            if (!session.Account.IsSignedIn) checkedAccountLikes = false;
            else if (!checkedAccountLikes)
            {
                checkedAccountLikes = true;
                session.RefreshAccountLikes();
            }
        }
        var songs = page switch
        {
            Page.Discover => session.Catalog,
            Page.Search => session.Results,
            Page.Saved => session.Saved,
            Page.History => session.History,
            Page.AccountLikes => session.AccountLikedSongs,
            _ => session.Queue,
        };
        string state = page switch
        {
            Page.Search => $"{session.Query}|{session.Searching}|{session.Message}",
            Page.AccountLikes => $"{session.Account.Status}|{session.AccountLikesStatus}|{session.AccountLikesTruncated}",
            _ => string.Empty
        };
        string? lastId = selectedSong()?.Id;
        bool followingCurrent = selectedIndex < 0 || lastId == observedCurrent;
        bool hadCurrent = observedCurrent != null;
        if (renderedState != state || !renderedSongs.SequenceEqual(songs))
        {
            renderedState = state;
            renderedSongs = songs.ToArray();
            results.Clear();
            rows.Clear();
            string group;
            if (page == Page.Discover)
            {
                group = "Candy 오리지널";
                results.Add(sectionTitle("YouTube Music 추천곡", ContentPicks.Songs.Count, null));
                addRows(ContentPicks.Songs, "YouTube Music 추천곡");
                var mix = new ContentButton("믹스 재생", FontAwesome.Solid.Play, () => session.PlayAt(0, session.Catalog), false)
                { Size = new Vector2(112, 28), Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight };
                results.Add(sectionTitle("Candy 오리지널", renderedSongs.Count, mix));
            }
            else
            {
                ContentButton? action = null;
                if (page == Page.Search && !session.Searching && !string.IsNullOrWhiteSpace(session.Query))
                {
                    string query = session.Query;
                    action = sectionAction("다시 검색", () => session.Search(query));
                }
                if (page == Page.AccountLikes && session.Account.IsSignedIn && session.AccountLikesStatus is not ("loading" or "guest"))
                {
                    action = sectionAction("새로고침", session.RefreshAccountLikes);
                }
                group = page switch
                {
                    Page.Queue => "다음 재생",
                    Page.Search => "검색 결과",
                    Page.AccountLikes => "좋아요 표시한 음악",
                    _ => "트랙 리스트"
                };
                if (renderedSongs.Count > 0 || action != null) results.Add(sectionTitle(group, renderedSongs.Count, action));
                if (page == Page.AccountLikes && session.AccountLikesTruncated)
                    results.Add(Look.Text($"목록에서 처음 {renderedSongs.Count}곡을 표시합니다.", 16, Look.Muted)
                        .With(text => text.Margin = new MarginPadding { Left = 16, Vertical = 8 }));
            }
            if (renderedSongs.Count > 0) addRows(renderedSongs, group);
            else results.Add(emptyState());
            if ((uint)selectedIndex >= rows.Count || rows[selectedIndex].Song.Id != lastId)
                selectedIndex = rows.FindIndex(row => row.Song.Id == lastId);
        }
        if (session.Current?.Id != observedCurrent)
        {
            observedCurrent = session.Current?.Id;
            int current = rows.FindIndex(row => row.Song.Id == observedCurrent);
            if (current >= 0 && followingCurrent && page != Page.Queue)
            {
                selectedIndex = current;
                if (hadCurrent && rows[current].IsLoaded)
                    scroll.ScrollIntoView(rows[current], extraScroll: 5);
            }
        }
        if (selectedIndex < 0 && rows.Count > 0) selectedIndex = 0;
        select(selectedIndex);
    }

    private static ContentButton sectionAction(string label, Action action) =>
        new(label, FontAwesome.Solid.SyncAlt, action, false)
        { Size = new Vector2(106, 28), Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight };

    private void addRows(IReadOnlyList<Song> songs, string group)
    {
        for (int i = 0; i < songs.Count; i++)
        {
            int index = i, absolute = rows.Count;
            Song song = songs[i];
            var row = new ContentTrackRow(session, textures, song,
                () => { keyboardSelected = false; select(absolute); },
                () =>
                {
                    select(absolute);
                    if (page == Page.Queue) session.PlayQueued(index);
                    else session.PlayAt(index, songs);
                },
                () => { if (page == Page.Queue) session.RemoveQueued(index); else session.Enqueue(song); },
                page == Page.Queue, s => SaveToPlaylist?.Invoke(s), scroll) { Group = group };
            row.SetGroupVisibility(!collapsedGroups.Contains((page, group)));
            rows.Add(row);
            results.Add(row);
        }
    }

    private Drawable sectionTitle(string title, int count, Drawable? trailing) =>
        new PanelGroup(title, count, !collapsedGroups.Contains((page, title)), expanded =>
        {
            if (expanded) collapsedGroups.Remove((page, title));
            else collapsedGroups.Add((page, title));
            foreach (var row in rows.Where(r => r.Group == title))
                row.SetGroupVisibility(expanded);
        }, trailing) { Margin = new MarginPadding { Vertical = 3 } };

    private Drawable emptyState()
    {
        var (icon, title, hint) = page switch
        {
            Page.Saved => (FontAwesome.Regular.Heart, "아직 좋아요 표시한 곡이 없어요", "트랙 옆의 하트를 누르면 여기에 모입니다."),
            Page.History => (FontAwesome.Regular.Clock, "최근 재생한 곡이 없어요", "음악을 재생하면 여기에서 다시 찾을 수 있습니다."),
            Page.Queue => (FontAwesome.Solid.ListUl, "대기열이 비어 있어요", "트랙 옆의 + 버튼으로 다음에 들을 곡을 추가하세요."),
            Page.AccountLikes when !session.Account.IsSignedIn || session.AccountLikesStatus == "guest" =>
                (FontAwesome.Solid.UserCircle, "계정을 연결해 주세요", "YouTube Music 계정으로 로그인하면 좋아요 표시한 음악을 들을 수 있어요."),
            Page.AccountLikes when session.AccountLikesStatus == "unavailable" =>
                (FontAwesome.Solid.SyncAlt, "목록을 불러올 수 없어요", "연결 상태를 확인하고 새로고침을 눌러 주세요."),
            Page.AccountLikes when session.AccountLikesStatus == "ready" =>
                (FontAwesome.Regular.Heart, "아직 좋아요 표시한 음악이 없어요", "YouTube Music에서 좋아요를 누른 음악이 여기에 표시됩니다."),
            Page.AccountLikes => (FontAwesome.Solid.SyncAlt, "좋아요 표시한 음악을 불러오는 중…", "YouTube Music 계정의 목록을 확인하고 있습니다."),
            Page.Search when session.Searching => (FontAwesome.Solid.Search, "검색 중…", "YouTube Music에서 곡을 찾고 있습니다."),
            Page.Search when string.IsNullOrWhiteSpace(session.Query) => (FontAwesome.Solid.Search, "어떤 곡을 듣고 싶으세요?", "곡이나 아티스트를 입력하고 Enter를 누르세요."),
            _ => (FontAwesome.Solid.Search, "검색 결과가 없어요", string.IsNullOrWhiteSpace(session.Message) ? "다른 검색어나 YouTube Music 링크를 입력해 보세요." : session.Message),
        };
        var heading = Look.Text(title, 24, bold: true);
        var detail = Look.Text(hint, 16, "#E7D6E3");
        heading.Anchor = heading.Origin = detail.Anchor = detail.Origin = Anchor.TopCentre;
        detail.AllowMultiline = true;
        detail.MaxWidth = 400;
        var symbol = Look.Icon(icon, 25, "#FF8ABB");
        symbol.Anchor = symbol.Origin = Anchor.Centre;
        var iconPanel = new Container
        {
            Anchor = Anchor.TopCentre,
            Origin = Anchor.TopCentre,
            Size = new Vector2(54),
            Masking = true,
            CornerRadius = 27,
            Children = [new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#614559") }, symbol]
        };
        var flow = new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 10),
            Children = [iconPanel, heading, detail],
        };
        if (page is Page.Saved or Page.History or Page.Queue)
        {
            flow.Add(new ContentButton("음악 둘러보기", FontAwesome.Solid.ArrowRight, () => navigate(Page.Discover), false)
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Size = new Vector2(154, 38),
                Margin = new MarginPadding { Top = 8 }
            });
        }
        if (page == Page.AccountLikes && (!session.Account.IsSignedIn || session.AccountLikesStatus == "guest"))
        {
            flow.Add(new ContentButton("계정 열기", FontAwesome.Solid.UserCircle, () => navigate(Page.Account), true)
            {
                Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Size = new Vector2(138, 38),
                Margin = new MarginPadding { Top = 8 }
            });
        }
        return new Container { RelativeSizeAxes = Axes.X, Height = 270, Child = flow };
    }

    protected override void Dispose(bool isDisposing)
    {
        session.Changed -= onSessionChanged;
        base.Dispose(isDisposing);
    }

    private partial class SearchInput : osu.Game.Graphics.UserInterface.BasicSearchTextBox
    {
        protected override bool AllowCommit => true;

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (ImeCompositionActive && e.Key is Key.Enter or Key.KeypadEnter)
            {
                FinalizeImeComposition(true);
                return true;
            }
            if (e.Key == Key.Escape && HasFocus)
            {
                if (ImeCompositionActive) return true;
                KillFocus();
                return true;
            }
            return base.OnKeyDown(e);
        }
    }
}
