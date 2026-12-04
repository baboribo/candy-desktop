using Candy.Desktop.Logic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Game;
using osu.Game.Graphics.Containers;
using osu.Game.Screens.Select;
using osuTK;

namespace Candy.Desktop.UI;

internal partial class ContentHero : CompositeDrawable
{
    private readonly MusicSession session;
    private readonly TextureStore textures;
    private readonly Container art;
    private readonly BeatmapTitleWedge wedge;
    public Drawable TitlePanel { get; }
    private Song? selected;
    private Drawable? previousArt;
    private string? lastArt;

    public ContentHero(MusicSession session, TextureStore textures, Action play, Action<string> search)
    {
        this.session = session;
        this.textures = textures;
        RelativeSizeAxes = Axes.Both;
        art = new Container { RelativeSizeAxes = Axes.Both, Masking = true };
        art.Add(new Sprite
        {
            RelativeSizeAxes = Axes.Both, Anchor = Anchor.Centre, Origin = Anchor.Centre,
            FillMode = FillMode.Fill, Texture = textures.Get("candy-skyline")
        });
        AddInternal(art);
        AddInternal(new Box
        {
            RelativeSizeAxes = Axes.Both, Width = .6f,
            Colour = ColourInfo.GradientHorizontal(Colour4.Black.Opacity(.3f), Colour4.Black.Opacity(0))
        });
        wedge = new BeatmapTitleWedge(play, () =>
        {
            if (selected != null) session.ToggleSaved(selected);
        }, term =>
        {
            if (!string.IsNullOrWhiteSpace(term)) search(term);
        });
        // Same corner-hiding offset, shear and anchor as the left column in SongSelect.
        TitlePanel = new Container
        {
            RelativeSizeAxes = Axes.X, Width = .45f, AutoSizeAxes = Axes.Y,
            Shear = OsuGame.SHEAR, Padding = new MarginPadding { Top = -20, Left = -20 },
            Child = new ShearAligningWrapper(wedge)
        };
    }

    public void ShowSong(Song? song, bool queueEntry)
    {
        if (song == null) return;
        selected = song;
        wedge.SetSong(song, !queueEntry && session.Current?.Id == song.Id && session.IsPlaying, session.IsSaved(song));
        var artKey = song.Id == "night-drive" ? "candy-skyline" : song.Cover;
        if (lastArt == artKey) return;
        previousArt?.FadeOut(400, Easing.OutQuint).Expire();
        previousArt = null;
        lastArt = artKey;
        if (artKey == "candy-skyline" || string.IsNullOrEmpty(artKey)) return;
        var image = new ContentCover(textures, song, backdrop: true) { RelativeSizeAxes = Axes.Both };
        art.Add(image);
        image.FadeTo(0).FadeTo(song.IsOnline ? .7f : .83f, 500, Easing.OutQuint);
        previousArt = image;
    }
}
