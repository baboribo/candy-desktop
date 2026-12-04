using Candy.Desktop.Logic;
using Candy.Desktop.UI;
using System.Diagnostics;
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
    private TransportBar transport = null!;
    private Container contentPanel = null!;
    private bool panelOpen;
    private nint windowHandle;
    private double nextWindowCheck;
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
        transport = new TransportBar(session, Navigate);
        toastText = Look.Text("", 16, Look.Light, true);
        toastText.MaxWidth = 700; toastText.Truncate = true;
        toastText.Margin = new MarginPadding { Horizontal = 15, Vertical = 10 };
        toast = new Container
        {
            Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre, Y = -TransportBar.BarHeight - 13,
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
                        contentPanel = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Top = PlayerToolbar.BarHeight, Bottom = TransportBar.BarHeight },
                            Child = screen
                        },
                        toolbar,
                        transport,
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
        resolveMainWindow();
        session.PlayerPanelRequested += onPanelRequested;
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
        if (view is AccountView)
            closePanel();
    }

    private void closePanel()
    {
        panelOpen = false;
        (view as AccountView)?.SetPanelOpen(false);
        session.ClosePlayerPanel();
    }

    private void closeAccountView()
    {
        if (panelOpen && CurrentPage == Page.Account) closePanel();
        else if (historyIndex > 0) historyStep(-1);
        else Navigate(Page.Discover);
    }

    private void onPanelRequested(bool visible)
    {
        if (visible && CurrentPage is not (Page.Account or Page.Service))
        {
            // A slow engine may finish opening after the listener already left the account page.
            session.ClosePlayerPanel();
            return;
        }
        panelOpen = visible;
        (view as AccountView)?.SetPanelOpen(visible);
        if (!visible && CurrentPage == Page.Service && historyIndex > 0) historyStep(-1);
    }

    private void renderPage(bool focus, int direction = 1)
    {
        // The transport stays outside both layers, and only the incoming layer accepts input.
        activeLayer?.Leave(direction);
        view = CurrentPage switch
        {
            Page.Lyrics => new LyricsView(session),
            Page.Playlists => new PlaylistsView(session, playlists),
            Page.Account or Page.Service => new AccountView(session, CurrentPage == Page.Service, Navigate, closeAccountView),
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
        if (e.ControlPressed && e.ShiftPressed && e.Key == Key.A)
        {
            if (CurrentPage is Page.Account or Page.Service) closeAccountView();
            else Navigate(Page.Account);
            return true;
        }
        if (CurrentPage is Page.Account or Page.Service && e.Key == Key.Escape)
        {
            closeAccountView();
            return true;
        }
        if (CurrentPage == Page.Account && !panelOpen && !session.Account.IsSignedIn && e.Key is Key.Enter or Key.KeypadEnter)
        {
            session.SignIn();
            return true;
        }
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
        toolbar.SetAccount(session.Account.IsSignedIn);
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
            if (windowHandle == 0 && OperatingSystem.IsWindows() && Time.Current >= nextWindowCheck)
            {
                resolveMainWindow();
                nextWindowCheck = Time.Current + 500;
            }
            session.Tick();
            Audio.Samples.Volume.Value = session.Volume;
        }
    }

    private void resolveMainWindow()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var process = Process.GetCurrentProcess();
        windowHandle = process.MainWindowHandle;
        if (windowHandle != 0)
        {
            session.ParentWindow = windowHandle;
            var savedProfile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Candy", "WebView2");
            if (Directory.Exists(savedProfile)) session.RefreshAccount();
        }
    }

    protected override void UpdateAfterChildren()
    {
        base.UpdateAfterChildren();
        if (transport == null || Host.Window is not { } window || DrawWidth <= 0 || DrawHeight <= 0) return;
        var client = window.ClientSize;
        float scaleX = client.Width / DrawWidth;
        float scaleY = client.Height / DrawHeight;
        var fullSlot = panelOpen ? (view as AccountView)?.PanelSlot : null;
        bool dock = fullSlot == null && session.Current?.IsOnline == true && (session.OnlinePlaybackActive || session.PlaybackError != null);
        float pixelsPerUnit = transport.DrawHeight > 0 ? transport.ScreenSpaceDrawQuad.AABBFloat.Height * scaleY / transport.DrawHeight : 1;
        transport.SetDockLayout(dock, pixelsPerUnit);
        if (contentPanel.Padding.Bottom != transport.Height)
        {
            contentPanel.Padding = new MarginPadding { Top = PlayerToolbar.BarHeight, Bottom = transport.Height };
            toast.Y = -transport.Height - 13;
        }
        Drawable? slot = fullSlot ?? (dock && session.PlaybackError == null ? transport.MediaSlot : null);
        if (slot == null || window.WindowState == osu.Framework.Platform.WindowState.Minimised || client.Width <= 0 || client.Height <= 0)
        {
            session.SetPlayerViewport(0, 0, 0, 0, false);
            return;
        }
        var bounds = slot.ScreenSpaceDrawQuad.AABBFloat;
        int x = Math.Clamp((int)MathF.Round(bounds.X * scaleX), 0, client.Width);
        int y = Math.Clamp((int)MathF.Round(bounds.Y * scaleY), 0, client.Height);
        int right = Math.Clamp((int)MathF.Round((bounds.X + bounds.Width) * scaleX), x, client.Width);
        int bottom = Math.Clamp((int)MathF.Round((bounds.Y + bounds.Height) * scaleY), y, client.Height);
        session.SetPlayerViewport(x, y, right - x, bottom - y, true, mediaOnly: fullSlot == null);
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
            session.PlayerPanelRequested -= onPanelRequested;
            session.Dispose();
        }
        base.Dispose(isDisposing);
    }
}
