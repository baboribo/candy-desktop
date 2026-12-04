// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See licenses/osu-lazer-MIT.txt. Adapted to Candy songs in place of WorkingBeatmap/Realm.

using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Music
{
    public partial class PlaylistOverlay : VisibilityContainer
    {
        private const float transition_duration = 600;
        public const float PLAYLIST_HEIGHT = 510;
        private Playlist list = null!;
        private PlaylistEntry[] entries = [];
        private bool ready;

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {


            Children = new Drawable[]
            {
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    CornerRadius = 5,
                    Masking = true,
                    EdgeEffect = new EdgeEffectParameters
                    {
                        Type = EdgeEffectType.Shadow,
                        Colour = Color4.Black.Opacity(40),
                        Radius = 5,
                    },
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            Colour = colours.Gray3,
                            RelativeSizeAxes = Axes.Both,
                        },
                        list = new Playlist
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Vertical = 10, Right = 10 },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            ready = true;
            list.RowData.AddRange(entries);
        }

        public void SetEntries(IEnumerable<PlaylistEntry> items)
        {
            entries = items.ToArray();
            if (!ready) return;
            list.RowData.Clear();
            list.RowData.AddRange(entries);
        }

        protected override void PopIn()
        {
            this.ResizeTo(new Vector2(1, RelativeSizeAxes.HasFlag(Axes.Y) ? 1f : PLAYLIST_HEIGHT), transition_duration, Easing.OutQuint);
            this.FadeIn(transition_duration, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            this.ResizeTo(new Vector2(1, 0), transition_duration, Easing.OutQuint);
            this.FadeOut(transition_duration);
        }

    }
}
