using Candy.Desktop.Logic;
using Candy.Desktop.UI;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;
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
    private const float transportHeight = TransportBar.BarHeight;
    private MusicSession session = null!;
    private PlaylistLibrary playlists = null!;
    private readonly Container screen = new() { RelativeSizeAxes = Axes.Both, Masking = true };
    private sealed class HistoryEntry(Page page)
    {
        public Page Page { get; } = page;
        public (string? SongId, int Index, double Scroll)? Position { get; set; }
    }

    private readonly List<HistoryEntry> history = [new(Page.Discover)];
    private int historyIndex;
    private Drawable? view;
    private TransitionLayer? activeLayer;
    private PlayerToolbar toolbar = null!;
    private Container toast = null!;
    private SpriteText toastText = null!;
    private string previousMessage = "";
    private Page CurrentPage => history[historyIndex].Page;

    protected override IDictionary<FrameworkSetting, object> GetFrameworkConfigDefaults() => new Dictionary<FrameworkSetting, object>
    {
        [FrameworkSetting.WindowedSize] = new DrawingSize(1280, 800),
        [FrameworkSetting.WindowMode] = WindowMode.Windowed,
        [FrameworkSetting.FrameSync] = FrameSync.VSync,
    };

    private readonly OsuMenuSamples menuSamples = new();

    protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
    {
        var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
        dependencies.Cache(new OsuColour());
        dependencies.Cache(new OverlayColourProvider(OverlayColourScheme.Blue));
        dependencies.Cache(menuSamples);
        return dependencies;
    }

    [BackgroundDependencyLoader]
    private void load()
    {
        Resources.AddStore(new NamespacedResourceStore<byte[]>(new DllResourceStore(GetType().Assembly), "Resources"));
        foreach (var face in new[] { "Inter/Inter-Regular", "Inter/Inter-SemiBold", "Inter/Inter-Bold", "Noto/Noto-Hangul" })
            AddFont(Resources, "Fonts/" + face);
        Add(menuSamples);
        var type = new FontStore(Host.Renderer, scaleAdjust: 64, minFilterMode: osu.Framework.Graphics.Textures.TextureFilteringMode.Linear);
        Fonts.AddStore(type);
        foreach (var face in new[] { "Candy-Regular", "Candy-Bold", "Candy-BoldItalic" }) AddFont(Resources, "Fonts/" + face, type);
        var cjk = new FontStore(Host.Renderer, scaleAdjust: 44, minFilterMode: osu.Framework.Graphics.Textures.TextureFilteringMode.Linear);
        Fonts.AddStore(cjk);
        foreach (var face in new[] { "Cjk-Regular", "Cjk-Bold" }) AddFont(Resources, "Fonts/" + face, cjk);

        string dataPath = Host.Storage.GetFullPath(string.Empty);
        session = new MusicSession(Audio.Tracks, job => Scheduler.Add(job), dataPath);
        playlists = new PlaylistLibrary(dataPath);
        toolbar = new PlayerToolbar(Navigate, () => historyStep(-1), () => historyStep(1));
        toastText = Look.Text("", 16, Look.Light, true);
        toastText.MaxWidth = 700; toastText.Truncate = true;
        toastText.Margin = new MarginPadding { Horizontal = 15, Vertical = 10 };
        toast = new Container
        {
            Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre, Y = -transportHeight - 13,
            AutoSizeAxes = Axes.Both, Alpha = 0, Masking = true, CornerRadius = 6,
            BorderThickness = 1, BorderColour = Look.PinkTheme.Dark1, Children = [Look.Fill("#3F2E40"), toastText],
        };
        Add(new DrawSizePreservingFillContainer
        {
            TargetDrawSize = new Vector2(1280, 780),
            Child = new OsuContextMenuContainer
            {
                RelativeSizeAxes = Axes.Both,
                Child = new OsuTooltipContainer(null!)
                {
                    RelativeSizeAxes = Axes.Both,
                    Children =
                    [
                        Look.Fill(Look.Ink),
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Top = PlayerToolbar.BarHeight, Bottom = transportHeight },
                            Child = screen
                        },
                        toolbar,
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
        rememberPage();
        if (historyIndex < history.Count - 1) history.RemoveRange(historyIndex + 1, history.Count - historyIndex - 1);
        history.Add(new HistoryEntry(page));
        if (history.Count > 80) history.RemoveAt(0);
        historyIndex = history.Count - 1;
        renderPage(focus);
    }

    private void historyStep(int by)
    {
        var next = Math.Clamp(historyIndex + by, 0, history.Count - 1);
        if (next == historyIndex) return;
        rememberPage();
        historyIndex = next;
        renderPage(false, Math.Sign(by));
    }

    private void rememberPage()
    {
        if (view is ContentView content)
            history[historyIndex].Position = content.NavigationPosition;
    }

    private void renderPage(bool focus, int direction = 1)
    {
        // The transport stays outside both layers, and only the incoming layer accepts input.
        activeLayer?.Leave(direction);
        view = CurrentPage switch
        {
            Page.Lyrics => new LyricsView(session),
            Page.Playlists => new PlaylistsView(session, playlists),
            _ => new ContentView(session, CurrentPage, page => navigateTo(page, false)) { SaveToPlaylist = choosePlaylist },
        };
        activeLayer = new TransitionLayer(view);
        screen.Add(activeLayer);
        activeLayer.Arrive(direction);
        if (view is ContentView content && history[historyIndex].Position is { } position)
            content.RestoreNavigationPosition(position.SongId, position.Index, position.Scroll);
        if (focus) (view as ContentView)?.FocusSearch();
        toolbar.SetPage(CurrentPage, historyIndex > 0, historyIndex + 1 < history.Count);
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
        if (session != null)
        {
            session.Tick();
            Audio.Samples.Volume.Value = session.Volume;
        }
    }

    private partial class TransitionLayer : Container
    {
        private bool leaving;
        public override bool PropagatePositionalInputSubTree => !leaving && base.PropagatePositionalInputSubTree;
        public override bool PropagateNonPositionalInputSubTree => !leaving && base.PropagateNonPositionalInputSubTree;

        public TransitionLayer(Drawable page)
        {
            RelativeSizeAxes = Axes.Both;
            Child = page;
        }

        public void Arrive(int direction)
        {
            this.MoveToX(direction * 32).MoveToX(0, 320, Easing.OutQuint);
            this.FadeInFromZero(240, Easing.OutQuint);
        }

        public void Leave(int direction)
        {
            leaving = true;
            this.MoveToX(-direction * 18, 160, Easing.OutQuint);
            this.FadeOut(150, Easing.OutQuint);
            Expire();
        }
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
