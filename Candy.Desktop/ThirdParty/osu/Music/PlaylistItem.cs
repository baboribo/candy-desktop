// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See licenses/osu-lazer-MIT.txt. Realm rows are replaced with Candy's song model.

using Candy.Desktop.Logic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Pooling;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.Containers;
using osuTK.Graphics;

namespace osu.Game.Overlays.Music;

public sealed record PlaylistEntry(Song Song, Action Play, bool Selected);

public partial class PlaylistItem : PoolableDrawable, IHasCurrentValue<PlaylistEntry>
{
    public Bindable<PlaylistEntry> Current { get => current.Current; set => current.Current = value; }
    private readonly BindableWithCurrent<PlaylistEntry> current = new();
    private MarqueeContainer text = null!;

    [Resolved]
    private OsuColour colours { get; set; } = null!;

    [BackgroundDependencyLoader]
    private void load()
    {
        RelativeSizeAxes = Axes.X;
        Height = 20;
        Masking = true;
        InternalChild = text = new MarqueeContainer
        {
            Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, RelativeSizeAxes = Axes.X,
            InitialMoveDelay = 0, AllowScrolling = false, Padding = new MarginPadding { Horizontal = 15 },
            CreateContent = () => new OsuSpriteText { Text = "" }
        };
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        Current.BindValueChanged(_ => onItemChanged(), true);
    }

    private void onItemChanged()
    {
        var entry = Current.Value;
        if (entry == null) return;
        text.CreateContent = () =>
        {
            var flow = new OsuTextFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
            };
            flow.AddText(entry.Song.Title, sprite => sprite.Font = OsuFont.GetFont(weight: FontWeight.Regular));
            flow.AddText(@"  ");
            flow.AddText(entry.Song.Artist, sprite =>
            {
                sprite.Font = OsuFont.GetFont(size: 14, weight: FontWeight.Bold);
                sprite.Colour = colours.Gray9;
            });
            return flow;
        };
        text.FadeColour(entry.Selected ? colours.Yellow : Color4.White, 100);
        FinishTransforms(true);
    }

    protected override bool OnClick(ClickEvent e) { Current.Value?.Play(); return true; }
    protected override bool OnHover(HoverEvent e) { text.AllowScrolling = true; return true; }
    protected override void OnHoverLost(HoverLostEvent e)
    {
        text.AllowScrolling = false;
        base.OnHoverLost(e);
    }
}
