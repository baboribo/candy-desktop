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

internal partial class ContentPicks : CompositeDrawable
{
    // Metadata from WEB_REMIX search and /next. Media and artwork remain on YouTube.
    private static readonly Song[] picks =
    [
        new("RgOQ-ArGc9s", "Big Trickcal", "코드", "YouTube Music", 192, "https://i.ytimg.com/vi/RgOQ-ArGc9s/hqdefault.jpg"),
        new("V6TEcoNUmc8", "Ditto", "NewJeans", "K-pop", 186, "https://yt3.googleusercontent.com/UWM-x77xhcEEAK8tKICtlDSxsYedoFxQhdiDPzW-Ww59DWs7rDQpD_idJQ6h5YEJruURgpEr1O-0oq5Y=w120-h120-l90-rj"),
        new("by4SYYWlhEs", "夜に駆ける", "YOASOBI", "J-pop", 262, "https://yt3.googleusercontent.com/-smFMOtNB5Zu8EINwbq_FQUXbBp2mguY2-w0MLxcVU0-osix9gV6IF3IuIBkeWlhck8RBQ9shgKCfDw=w120-h120-l90-rj"),
        new("K8v_DaCcORQ", "Midnight City", "M83", "Synth-pop", 244, "https://yt3.googleusercontent.com/FtKxpe4wQSomNk3HGvUMyqHTyy6h56Oey4dJhPJeioRIMCvXVj1pRCHo1zBCTYYoRXQEVgNDfhB1Hg2O=w120-h120-l90-rj"),
    ];
    private readonly Pick[] cards;

    public ContentPicks(MusicSession session, TextureStore textures, Action<Song> saveToPlaylist)
    {
        RelativeSizeAxes = Axes.X;
        cards = picks.Select(song => new Pick(session, textures, song, () => session.Play(song, picks), saveToPlaylist)).ToArray();
        InternalChildren = cards;
    }

    protected override void Update()
    {
        base.Update();
        int columns = DrawWidth >= 870 ? 4 : 2;
        float width = (DrawWidth - (columns - 1) * 8) / columns;
        Height = columns == 4 ? 88 : 176;
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].Width = width;
            cards[i].Position = new Vector2(i % columns * (width + 8), i / columns * 88);
        }
    }

    public void RefreshState()
    {
        foreach (var card in cards) card.RefreshState();
    }

    private partial class Pick : ClickableContainer, IHasTooltip, IHasContextMenu
    {
        private readonly Song song;
        private readonly MusicSession session;
        private readonly Box hover;
        private readonly ContentRowAction heart;
        private readonly SpriteText title,artist;
        private readonly Action<Song> saveToPlaylist;
        public LocalisableString TooltipText => $"{song.Title} · {song.Artist}  |  우클릭으로 더 보기";
        public MenuItem[] ContextMenuItems => TrackMenu.Items(session, song, saveToPlaylist);

        public Pick(MusicSession session, TextureStore textures, Song song, Action play, Action<Song> saveToPlaylist)
        {
            this.session = session;
            this.song = song;
            this.saveToPlaylist = saveToPlaylist;
            Action = play;
            Height = 80;
            Masking = true;
            CornerRadius = 5;
            BorderColour = Look.C("#343A36");
            BorderThickness = 1;
            title = Look.Text(song.Title, 19, bold:true);
            title.Position = new Vector2(69, 10);
            artist = Look.Text(song.Artist, 15, "#B3BCB6");
            artist.Position = new Vector2(69, 32);
            artist.Truncate = title.Truncate = true;
            heart = new ContentRowAction(FontAwesome.Regular.Heart, "좋아요", () => session.ToggleSaved(song), -25);
            heart.Anchor = heart.Origin = Anchor.BottomRight;
            heart.Y = -1;
            heart.Size = new Vector2(26);
            var plus = new ContentRowAction(FontAwesome.Solid.Plus, "대기열에 추가", () => session.Enqueue(song), -2)
            { Anchor = Anchor.BottomRight, Origin = Anchor.BottomRight, Y = -1, Size = new Vector2(26) };
            var duration = Look.Text($"{(int)song.Seconds / 60}:{(int)song.Seconds % 60:00}", 13, "#94A298",true);
            duration.Position = new Vector2(69, 58);
            Children =
            [
                new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#1C211F") },
                hover = new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#C7FA63"), Alpha = 0 },
                new ContentCover(textures, song) { Position = new Vector2(8, 9), Size = new Vector2(53,62) },
                title, artist, duration, heart, plus,
            ];
        }
        public void RefreshState()
        {
            bool saved = session.IsSaved(song);
            heart.SetIcon(saved ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart, saved ? "#C7FA63" : "#A8B0AB", saved ? "좋아요 취소" : "좋아요");
            title.Colour = Look.C(session.Current?.Id == song.Id ? "#C7FA63" : Look.Light);
        }
        protected override void Update()
        {
            base.Update();
            artist.MaxWidth = title.MaxWidth = Math.Max(20, DrawWidth - 77);
        }
        protected override bool OnHover(HoverEvent e)
        {
            hover.FadeTo(.095f, 120, Easing.OutQuint);
            return true;
        }
        protected override void OnHoverLost(HoverLostEvent e)
        {
            hover.FadeOut(340, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }
}
