using Candy.Desktop.Logic;
using Candy.Desktop.UI;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.IO.Stores;
using osuTK;
using osuTK.Input;
using DrawingSize = System.Drawing.Size;

namespace Candy.Desktop;

public partial class CandyGame : Game
{
    private const float transportHeight = 91;
    private MusicSession session = null!;
    private PlaylistLibrary playlists = null!;
    private readonly Container screen = new() { RelativeSizeAxes = Axes.Both, Masking = true };
    private readonly List<Page> history = [Page.Discover];
    private int historyIndex;
    private Drawable? view;
    private NavigationRail rail = null!;
    private PageHeader header = null!;
    private Container toast = null!;
    private SpriteText toastText = null!;
    private string previousMessage = "";
    private Page CurrentPage => history[historyIndex];

    protected override IDictionary<FrameworkSetting, object> GetFrameworkConfigDefaults() => new Dictionary<FrameworkSetting, object>
    {
        [FrameworkSetting.WindowedSize] = new DrawingSize(1280, 800),
        [FrameworkSetting.WindowMode] = WindowMode.Windowed,
        [FrameworkSetting.FrameSync] = FrameSync.VSync,
    };

    [BackgroundDependencyLoader]
    private void load()
    {
        Resources.AddStore(new NamespacedResourceStore<byte[]>(new DllResourceStore(GetType().Assembly), "Resources"));
        var type = new FontStore(Host.Renderer, scaleAdjust: 64, minFilterMode: osu.Framework.Graphics.Textures.TextureFilteringMode.Linear);
        Fonts.AddStore(type);
        foreach (var face in new[] { "Candy-Regular", "Candy-Bold", "Candy-BoldItalic" }) AddFont(Resources, "Fonts/" + face, type);
        var cjk = new FontStore(Host.Renderer, scaleAdjust: 44, minFilterMode: osu.Framework.Graphics.Textures.TextureFilteringMode.Linear);
        Fonts.AddStore(cjk);
        foreach (var face in new[] { "Cjk-Regular", "Cjk-Bold" }) AddFont(Resources, "Fonts/" + face, cjk);

        string dataPath = Host.Storage.GetFullPath(string.Empty);
        session = new MusicSession(Audio.Tracks, job => Scheduler.Add(job), dataPath);
        playlists = new PlaylistLibrary(dataPath);
        rail = new NavigationRail(session, Navigate);
        header = new PageHeader(() => historyStep(-1), () => historyStep(1), () => Navigate(Page.Search));
        toastText = Look.Text("", 16, Look.Light, true);
        toastText.MaxWidth = 700; toastText.Truncate = true;
        toastText.Margin = new MarginPadding { Horizontal = 15, Vertical = 10 };
        toast = new Container
        {
            Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre, Y = -transportHeight - 13,
            AutoSizeAxes = Axes.Both, Alpha = 0, Masking = true, CornerRadius = 6,
            BorderThickness = 1, BorderColour = Look.C("#4D5A45"), Children = [Look.Fill("#282F26"), toastText],
        };
        Add(new DrawSizePreservingFillContainer
        {
            TargetDrawSize = new Vector2(1280, 780),
            Child = new SongMenuLayer
            {
                RelativeSizeAxes = Axes.Both,
                Child = new TooltipContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Children =
                    [
                        Look.Fill(Look.Ink),
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Bottom = transportHeight },
                            Children = [
                                rail,
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Left = NavigationRail.RailWidth },
                                    Children = [
                                        new Container { RelativeSizeAxes = Axes.Both, Padding = new MarginPadding { Top = 64 }, Child = screen },
                                        header
                                    ]
                                }
                            ]
                        },
                        new TransportBar(session, Navigate),
                        toast
                    ]
                }
            }
        });
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        if (Host.Window is { } window)
        {
            window.Title = Program.WindowTitle;
            window.MinSize = new DrawingSize(870, 540);
            using var icon = Resources.GetStream("Textures/candy-mark.png");
            if (icon != null) window.SetIconFromStream(icon);
        }
        renderPage(false);
        session.Changed += onSessionChanged;
        onSessionChanged();
    }

    private void Navigate(Page page) => navigateTo(page, page == Page.Search);

    private void navigateTo(Page page, bool focus)
    {
        if (page == CurrentPage)
        {
            if (focus) (view as ContentView)?.FocusSearch();
            return;
        }
        if (historyIndex < history.Count - 1) history.RemoveRange(historyIndex + 1, history.Count - historyIndex - 1);
        history.Add(page);
        if (history.Count > 80) history.RemoveAt(0);
        historyIndex = history.Count - 1;
        renderPage(focus);
    }

    private void historyStep(int by)
    {
        var next = Math.Clamp(historyIndex + by, 0, history.Count - 1);
        if (next == historyIndex) return;
        historyIndex = next;
        renderPage(false);
    }

    private void renderPage(bool focus)
    {
        screen.Clear();
        view = CurrentPage switch
        {
            Page.Lyrics => new LyricsView(session),
            Page.Playlists => new PlaylistsView(session, playlists),
            _ => new ContentView(session, CurrentPage, page => navigateTo(page, false)) { SaveToPlaylist = choosePlaylist },
        };
        screen.Add(view);
        if (focus) (view as ContentView)?.FocusSearch();
        rail.Select(CurrentPage);
        header.SetPage(CurrentPage, historyIndex > 0, historyIndex + 1 < history.Count);
    }

    private void choosePlaylist(Song song)
    {
        navigateTo(Page.Playlists, false);
        (view as PlaylistsView)?.ChooseDestination(song);
    }

    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (e.Repeat) return base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.PlayPause: session.TogglePlayback(); return true;
            case Key.TrackNext: session.Next(); return true;
            case Key.TrackPrevious: session.Previous(); return true;
        }
        if (e.ControlPressed && e.Key == Key.K) { Navigate(Page.Search); return true; }
        if (e.AltPressed && e.Key is Key.Left or Key.Right) { historyStep(e.Key == Key.Left ? -1 : 1); return true; }
        if (GetContainingInputManager()?.FocusedDrawable is TextBox) return base.OnKeyDown(e);
        if (e.ControlPressed && e.Key == Key.Right) { session.Next(); return true; }
        if (e.ControlPressed && e.Key == Key.Left) { session.Previous(); return true; }
        if (e.Key == Key.Space && !e.ControlPressed && !e.AltPressed) { session.TogglePlayback(); return true; }
        if (e.Key == Key.Escape && historyIndex > 0) { historyStep(-1); return true; }
        return base.OnKeyDown(e);
    }

    private void onSessionChanged()
    {
        var message = session.Message;
        if (message != previousMessage && !string.IsNullOrWhiteSpace(message))
        {
            toastText.Text = message;
            toast.ClearTransforms();
            toast.FadeInFromZero(140).Delay(4800).FadeOut(250);
        }
        previousMessage = message;
    }

    protected override void Update()
    {
        base.Update();
        session?.Tick();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (isDisposing && session != null)
        {
            session.Changed -= onSessionChanged;
            session.Dispose();
        }
        base.Dispose(isDisposing);
    }
}
