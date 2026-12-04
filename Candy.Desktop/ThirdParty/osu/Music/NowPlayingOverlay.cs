// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See licenses/osu-lazer-MIT.txt. Adapted to Candy songs in place of WorkingBeatmap/Realm.

using System;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.Music;
using osuTK;
using osuTK.Graphics;

using Candy.Desktop.Logic;
using Candy.Desktop.UI;

namespace osu.Game.Overlays
{
    /// <summary>The lazer player panel, docked in Candy's desktop footer.</summary>
    public partial class NowPlayingOverlay : Container
    {
        public const double TRACK_DRAG_SEEK_DEBOUNCE = 40;
        private const float player_width = 400;
        private const float player_height = 130;
        private const float transition_length = 500;
        private const float progress_height = 10;
        private const float bottom_black_area_height = 55;
        private const float margin = 10;

        private Drawable background = null!;
        private ProgressBar progressBar = null!;

        private IconButton prevButton = null!;
        private IconButton playButton = null!;
        private IconButton nextButton = null!;
        private MusicIconButton shuffleButton = null!;
        private IconButton playlistButton = null!;

        private MarqueeContainer title = null!, artist = null!;

        private PlaylistOverlay playlist = null!;

        private Container dragContainer = null!;
        private Container playerContainer = null!;
        private Container playlistContainer = null!;


        [Resolved]
        private OsuColour colours { get; set; } = null!;
        private readonly MusicSession session;
        private TextureStore textures = null!;
        private int transitionDirection;
        private Song? displayed;
        private Song[] listed = [];
        private static readonly FontUsage title_font = OsuFont.GetFont(size: 25, italics: true);
        private static readonly FontUsage artist_font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold, italics: true);


        public NowPlayingOverlay(MusicSession session)
        {
            this.session = session;
            Width = player_width;
            Height = player_height;
        }
        [BackgroundDependencyLoader]
        private void load(TextureStore textures)
        {
            this.textures = textures;
            Children = new Drawable[]
            {
                dragContainer = new DragContainer
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.X,
                    Children = new Drawable[]
                    {
                        playerContainer = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = player_height,
                            Masking = true,
                            CornerRadius = 5,
                            EdgeEffect = new EdgeEffectParameters
                            {
                                Type = EdgeEffectType.Shadow,
                                Colour = Color4.Black.Opacity(40),
                                Radius = 5,
                            },
                            Children = new[]
                            {
                                background = Empty(),
                                title = new MarqueeContainer
                                {
                                    Origin = Anchor.BottomCentre,
                                    Anchor = Anchor.TopCentre,
                                    Position = new Vector2(0, 40),
                                    Colour = Color4.White,
                                    CreateContent = () => new OsuSpriteText
                                    {
                                        Font = title_font,
                                        Text = @"Nothing to play",
                                        Anchor = Anchor.Centre,
                                        Origin = Anchor.Centre,
                                    },
                                    NonOverflowingContentAnchor = Anchor.Centre,
                                    Padding = new MarginPadding { Horizontal = 15 },
                                },
                                artist = new MarqueeContainer
                                {
                                    Origin = Anchor.TopCentre,
                                    Anchor = Anchor.TopCentre,
                                    Position = new Vector2(0, 45),
                                    Colour = Color4.White,
                                    CreateContent = () => new OsuSpriteText
                                    {
                                        Font = artist_font,
                                        Text = @"Nothing to play",
                                        Anchor = Anchor.Centre,
                                        Origin = Anchor.Centre,
                                    },
                                    NonOverflowingContentAnchor = Anchor.Centre,
                                    Padding = new MarginPadding { Horizontal = 15 },
                                },
                                new Container
                                {
                                    Padding = new MarginPadding { Bottom = progress_height },
                                    Height = bottom_black_area_height,
                                    RelativeSizeAxes = Axes.X,
                                    Origin = Anchor.BottomCentre,
                                    Anchor = Anchor.BottomCentre,
                                    Children = new Drawable[]
                                    {
                                        new FillFlowContainer<IconButton>
                                        {
                                            AutoSizeAxes = Axes.Both,
                                            Direction = FillDirection.Horizontal,
                                            Spacing = new Vector2(5),
                                            Origin = Anchor.Centre,
                                            Anchor = Anchor.Centre,
                                            Children = new[]
                                            {
                                                prevButton = new MusicIconButton
                                                {
                                                    Anchor = Anchor.Centre,
                                                    Origin = Anchor.Centre,
                                                    Action = () => changeTrack(-1, session.Previous), TooltipText = "이전 곡",
                                                    Icon = FontAwesome.Solid.StepBackward,
                                                },
                                                playButton = new MusicIconButton
                                                {
                                                    Anchor = Anchor.Centre,
                                                    Origin = Anchor.Centre,
                                                    Scale = new Vector2(1.4f),
                                                    IconScale = new Vector2(1.4f),
                                                    Action = session.TogglePlayback, TooltipText = "재생 / 일시정지",
                                                    Icon = FontAwesome.Regular.PlayCircle,
                                                },
                                                nextButton = new MusicIconButton
                                                {
                                                    Anchor = Anchor.Centre,
                                                    Origin = Anchor.Centre,
                                                    Action = () => changeTrack(1, session.Next), TooltipText = "다음 곡",
                                                    Icon = FontAwesome.Solid.StepForward,
                                                },
                                            }
                                        },
                                        shuffleButton = new MusicIconButton
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.Centre,
                                            Position = new Vector2(bottom_black_area_height / 2, 0),
                                            Action = session.ToggleShuffle, TooltipText = "셔플",
                                            Icon = FontAwesome.Solid.Random,
                                        },
                                        playlistButton = new MusicIconButton
                                        {
                                            Origin = Anchor.Centre,
                                            Anchor = Anchor.CentreRight,
                                            Position = new Vector2(-bottom_black_area_height / 2, 0),
                                            Icon = FontAwesome.Solid.Bars,
                                            TooltipText = "현재 곡과 대기열", Action = togglePlaylist
                                        },
                                    }
                                },
                                progressBar = new HoverableProgressBar
                                {
                                    Origin = Anchor.BottomCentre,
                                    Anchor = Anchor.BottomCentre,
                                    Height = progress_height / 2,
                                    FillColour = colours.Yellow,
                                    BackgroundColour = colours.YellowDarker.Opacity(0.5f),
                                    OnSeek = onSeek,
                                    OnCommit = onCommit,
                                }
                            },
                        },
                        playlistContainer = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            // The permanent desktop transport docks at the bottom, so unfold the original list upward.
                            Anchor = Anchor.TopCentre, Origin = Anchor.BottomCentre,
                            Y = -margin, Height = 240,
                            Child = playlist = new PlaylistOverlay { RelativeSizeAxes = Axes.Both,
                                Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre },
                        }
                    }
                },
            };
        }

        private double? lastSeekGameTime;
        private double? lastSeekAudioTargetTime;

        private void onSeek(double progress)
        {
            if (!session.IsPlaying || lastSeekGameTime == null || Time.Current - lastSeekGameTime > TRACK_DRAG_SEEK_DEBOUNCE)
            {
                session.Seek(progress);
                lastSeekGameTime = Time.Current;
                lastSeekAudioTargetTime = progress;
            }
        }

        private void onCommit(double progress)
        {
            // Avoid a second seek to the same location, which could occur when using keyboard navigation from `OnSeek` and subsequent `OnCommit` calls.
            if (progress != lastSeekAudioTargetTime)
                session.Seek(progress);

            lastSeekGameTime = null;
            lastSeekAudioTargetTime = null;
        }


        private void changeTrack(int direction, Action action)
        {
            transitionDirection = direction;
            action();
            transitionDirection = 0;
        }

        private void togglePlaylist() => playlist.ToggleVisibility();

        protected override void LoadComplete()
        {
            base.LoadComplete();
            dragContainer.Height = player_height;
            playlist.State.BindValueChanged(s => playlistButton.FadeColour(
                s.NewValue == Visibility.Visible ? colours.Yellow : Color4.White, 200, Easing.OutQuint), true);
            session.Changed += updateTrack;
            updateTrack();
            this.FadeInFromZero(transition_length, Easing.OutQuint);
            dragContainer.ScaleTo(.9f).ScaleTo(1, transition_length, Easing.OutElasticHalf);
        }

        private void updateTrack()
        {
            var song = session.Current;
            bool changedSong = song?.Id != displayed?.Id;
            if (displayed != song)
            {
                title.CreateContent = () => new OsuSpriteText
                {
                    Text = song?.Title ?? "재생할 곡 없음", Font = title_font, Anchor = Anchor.Centre, Origin = Anchor.Centre
                };
                artist.CreateContent = () => new OsuSpriteText
                {
                    Text = song?.Artist ?? "", Font = artist_font, Anchor = Anchor.Centre, Origin = Anchor.Centre
                };
                if (song != null && (changedSong || song.Cover != displayed?.Cover))
                {
                    var art = new Background(textures, song) { Depth = float.MaxValue };
                    if (displayed != null)
                    {
                        int direction = transitionDirection != 0 ? transitionDirection : 1;
                        art.MoveToX(player_width * direction).MoveToX(0, 500, Easing.OutCubic);
                        background.MoveToX(-player_width * direction, 500, Easing.OutCubic);
                    }
                    background.Expire();
                    background = art;
                    playerContainer.Add(art);
                }
                displayed = song;
            }

            shuffleButton.FadeColour(session.Shuffle ? colours.Yellow : Color4.White, 200, Easing.OutQuint);
            playButton.Icon = session.Busy ? FontAwesome.Solid.CircleNotch :
                session.IsPlaying ? FontAwesome.Regular.PauseCircle : FontAwesome.Regular.PlayCircle;
            playlistButton.Enabled.Value = song != null || session.Queue.Count > 0;
            playButton.Enabled.Value = song != null;
            nextButton.Enabled.Value = session.Queue.Count > 0;
            prevButton.Enabled.Value = song != null;

            Song[] queue = song == null ? session.Queue.ToArray() : session.Queue.Prepend(song).ToArray();
            if (listed.SequenceEqual(queue)) return;
            listed = queue;
            playlist.SetEntries(queue.Select((entry, i) =>
                new PlaylistEntry(entry, () =>
                {
                    if (i == 0 && song != null)
                    {
                        session.Seek(0);
                        if (!session.IsPlaying) session.TogglePlayback();
                    }
                    else session.PlayQueued(i - (song == null ? 0 : 1));
                }, i == 0 && song != null)));
            playlistContainer.Height = Math.Clamp(queue.Length * 20 + 20, 40, PlaylistOverlay.PLAYLIST_HEIGHT);
        }

        protected override void Update()
        {
            base.Update();
            if (!progressBar.Seeking)
            {
                progressBar.EndTime = Math.Max(.001, session.Duration);
                progressBar.CurrentTime = Math.Min(session.Position, Math.Max(.001, session.Duration));
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            session.Changed -= updateTrack;
            base.Dispose(isDisposing);
        }
        private partial class MusicIconButton : IconButton
        {
            public MusicIconButton()
            {
                AutoSizeAxes = Axes.Both;
            }

            [BackgroundDependencyLoader]
            private void load(OsuColour colours)
            {
                HoverColour = colours.YellowDark.Opacity(0.6f);
                FlashColour = colours.Yellow;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                // works with AutoSizeAxes above to make buttons autosize with the scale animation.
                Content.AutoSizeAxes = Axes.None;
                Content.Size = new Vector2(DEFAULT_BUTTON_SIZE);
            }
        }


        private partial class Background : Container
        {
            public Background(TextureStore textures, Song song)
            {
                RelativeSizeAxes = Axes.Both;
                Children = new Drawable[]
                {
                    new ContentCover(textures, song) { RelativeSizeAxes = Axes.Both, Colour = OsuColour.Gray(150) },
                    new Box
                    {
                        RelativeSizeAxes = Axes.X, Height = bottom_black_area_height,
                        Origin = Anchor.BottomCentre, Anchor = Anchor.BottomCentre, Colour = Color4.Black.Opacity(.5f)
                    }
                };
            }
        }
        private partial class DragContainer : Container
        {
            protected override bool OnDragStart(DragStartEvent e)
            {
                return true;
            }

            protected override void OnDrag(DragEvent e)
            {
                Vector2 change = e.MousePosition - e.MouseDownPosition;

                // Diminish the drag distance as we go further to simulate "rubber band" feeling.
                change *= change.Length <= 0 ? 0 : MathF.Pow(change.Length, 0.7f) / change.Length;

                this.MoveTo(change);
            }

            protected override void OnDragEnd(DragEndEvent e)
            {
                this.MoveTo(Vector2.Zero, 800, Easing.OutElastic);
                base.OnDragEnd(e);
            }
        }

        private partial class HoverableProgressBar : ProgressBar
        {
            public override bool HandleNonPositionalInput => IsHovered;

            public HoverableProgressBar()
                : base(true)
            {
            }

            protected override bool OnHover(HoverEvent e)
            {
                this.ResizeHeightTo(progress_height, 500, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                this.ResizeHeightTo(progress_height / 2, 500, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }
    }
}
