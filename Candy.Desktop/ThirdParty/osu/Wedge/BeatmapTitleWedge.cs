// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See licenses/osu-lazer-MIT.txt. Port of Screens/Select/BeatmapTitleWedge.cs.
// Candy binds track metadata and library actions in place of beatmap, mod and ranking services.
using Candy.Desktop.Logic;
using Candy.Desktop.UI;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osuTK;

namespace osu.Game.Screens.Select
{
    internal partial class BeatmapTitleWedge : VisibilityContainer
    {
        private const float corner_radius = 10;
        protected override bool StartHidden => true;
        private readonly Action playSong, saveSong;
        private readonly Action<string?> searchSong;
        private SourcePill statusPill = null!;
        private OsuHoverContainer titleLink = null!, artistLink = null!;
        private MarqueeContainer titleLabel = null!, artistLabel = null!;
        private FillFlowContainer statisticsFlow = null!;
        private Statistic lengthStatistic = null!, genreStatistic = null!;
        private ContentButton play = null!, save = null!;
        private Song? current;
        private bool playing, saved;

        public BeatmapTitleWedge(Action playSong, Action saveSong, Action<string?> searchSong)
        {
            this.playSong = playSong;
            this.saveSong = saveSong;
            this.searchSong = searchSong;
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = corner_radius;

            InternalChildren = new Drawable[]
            {
                new WedgeBackground(),
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding
                    {
                        Top = 32f,
                        Left = 32f
                    },
                    Spacing = new Vector2(0f, 4f),
                    Children = new Drawable[]
                    {
                        new ShearAligningWrapper(statusPill = new SourcePill
                        {
                            Shear = -OsuGame.SHEAR,
                            TextSize = OsuFont.Style.Caption1.Size,
                            TextPadding = new MarginPadding { Horizontal = 6, Vertical = 1 },
                        }),
                        new ShearAligningWrapper(new Container
                        {
                            Shear = -OsuGame.SHEAR,
                            RelativeSizeAxes = Axes.X,
                            Height = OsuFont.Style.Title.Size,
                            Margin = new MarginPadding { Bottom = -4f },
                            Child = titleLink = new OsuHoverContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Child = titleLabel = new MarqueeContainer
                                {
                                    OverflowSpacing = 50,
                                    CreateContent = () => new OsuSpriteText(),
                                }
                            }
                        }),
                        new ShearAligningWrapper(new Container
                        {
                            Shear = -OsuGame.SHEAR,
                            RelativeSizeAxes = Axes.X,
                            Height = OsuFont.Style.Heading2.Size,
                            Margin = new MarginPadding { Left = 1f },
                            Child = artistLink = new OsuHoverContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Child = artistLabel = new MarqueeContainer
                                {
                                    OverflowSpacing = 50,
                                    CreateContent = () => new OsuSpriteText(),
                                }
                            }
                        }),
                        new ShearAligningWrapper(statisticsFlow = new FillFlowContainer
                        {
                            Shear = -OsuGame.SHEAR,
                            AutoSizeAxes = Axes.X,
                            Height = 30,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(2f, 0f),
                            Children = [
                                lengthStatistic = new Statistic(FontAwesome.Regular.Clock, true, 32, 46) { Margin = new MarginPadding { Left = -32 }, TooltipText = "곡 길이" },
                                genreStatistic = new Statistic(FontAwesome.Solid.Music) { TooltipText = "장르 / 출처", Margin = new MarginPadding { Left = 7 } }
                            ]
                        }),
                        new ShearAligningWrapper(new FillFlowContainer
                        {
                            Shear = -OsuGame.SHEAR,
                            Direction = FillDirection.Horizontal,
                            AutoSizeAxes = Axes.Both,
                            Margin = new MarginPadding { Top = 3, Bottom = 12 },
                            Spacing = new Vector2(8, 0),
                            Children = [
                                play = new ContentButton("곡 재생", FontAwesome.Solid.Play, playSong, true) { Size = new Vector2(126, 36) },
                                save = new ContentButton("좋아요", FontAwesome.Regular.Heart, saveSong, false) { Size = new Vector2(126, 36) }
                            ]
                        })
                    }
                }
            };
            titleLink.Action = () => searchSong(current?.Title);
            artistLink.Action = () => searchSong(current?.Artist);
            statisticsFlow.AutoSizeDuration = 100;
            statisticsFlow.AutoSizeEasing = Easing.OutQuint;
            display();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            display();
        }

        public void SetSong(Song song, bool isPlaying, bool isSaved)
        {
            bool metadataChanged = current != song;
            current = song;
            playing = isPlaying;
            saved = isSaved;
            Show();
            if (IsLoaded) display(metadataChanged);
        }

        private void display(bool metadataChanged = true)
        {
            if (current is not { } song) return;
            if (metadataChanged)
            {
                statusPill.SetSource(song.IsOnline);
                titleLabel.CreateContent = () => new OsuSpriteText { Text = song.Title, Shadow = true, Font = OsuFont.Style.Title };
                artistLabel.CreateContent = () => new OsuSpriteText { Text = song.Artist, Shadow = true, Font = OsuFont.Style.Heading2 };
                int seconds = (int)song.Seconds;
                lengthStatistic.Text = seconds > 0 ? $"{seconds / 60}:{seconds % 60:00}" : "—";
                genreStatistic.Text = song.Genre;
            }
            play.UpdateLabel(playing ? "일시 정지" : "곡 재생", playing ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play);
            save.UpdateLabel(saved ? "좋아요 취소" : "좋아요", saved ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart);
        }

        protected override void PopIn()
        {
            this.MoveToX(0, 600, Easing.OutQuint).FadeIn(200, Easing.In);
        }

        protected override void PopOut()
        {
            this.MoveToX(-150, 600, Easing.OutQuint).FadeOut(200, Easing.In);
        }
    }
}
