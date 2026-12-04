// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See THIRD-PARTY-NOTICES.md in the Candy distribution.
// Source: ppy/osu@78282ec7ff692bc06498313a341cb7b300f349b6 osu.Game/Screens/Select/PanelGroup.cs
// Candy adaptation: the host passes group title/count and an optional music action. Pressing the header collapses/expands its song rows.

using System;
using System.Diagnostics;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Game.Graphics;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.Carousel;
using osu.Game.Graphics.Sprites;

using osu.Game.Overlays;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select
{
    public partial class PanelGroup : Panel
    {
        public const float HEIGHT = CarouselItem.DEFAULT_HEIGHT * 1.2f;

        private Drawable iconContainer = null!;
        private OsuSpriteText titleText = null!;
        private TrianglesV2 triangles = null!;
        private CircularContainer countPill = null!;
        private OsuSpriteText countText = null!;
        private Box glow = null!;

        private readonly Drawable? trailingAction;
        private readonly Action<bool> setExpanded;
        public PanelGroup(string title, int count, bool expanded, Action<bool> setExpanded, Drawable? trailingAction = null)
        {
            Item = new CarouselItem(title) { DepthLayer = -2, NestedItemCount = count, DrawHeight = HEIGHT };
            this.trailingAction = trailingAction;
            this.setExpanded = setExpanded;
            Expanded.Value = expanded;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Height = HEIGHT;

            Icon = iconContainer = new Container
            {
                AlwaysPresent = true,
                RelativeSizeAxes = Axes.Y,
                Alpha = 0f,
                Child = new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Icon = FontAwesome.Solid.ChevronDown,
                    Size = new Vector2(12),
                    Colour = ColourProvider.Background3,
                },
            };

            Background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = ColourProvider.Highlight1,
            };

            AccentColour = ColourProvider.Highlight1;
            Content.Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ColourProvider.Background5,
                },
                triangles = new TrianglesV2
                {
                    RelativeSizeAxes = Axes.Both,
                    Thickness = 0.02f,
                    SpawnRatio = 0.6f,
                    Colour = ColourInfo.GradientHorizontal(ColourProvider.Background6, ColourProvider.Background5)
                },
                glow = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Width = 0.5f,
                    Colour = ColourInfo.GradientHorizontal(ColourProvider.Highlight1, ColourProvider.Highlight1.Opacity(0f)),
                },
                titleText = new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Font = OsuFont.Style.Heading2,
                    UseFullGlyphHeight = false,
                    X = 10f,
                },
                countPill = new CircularContainer
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Size = new Vector2(50f, 14f),
                    Margin = new MarginPadding { Right = 30f },
                    Masking = true,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.Black.Opacity(0.7f),
                        },
                        countText = new OsuSpriteText
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Font = OsuFont.Style.Caption1.With(weight: FontWeight.Bold),
                            UseFullGlyphHeight = false,
                        }
                    },
                },
            };
            if (trailingAction != null) TopLevelContent.Add(trailingAction);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Expanded.BindValueChanged(_ => onExpanded(), true);
        }

        private void onExpanded()
        {
            const float duration = 500;

            iconContainer.ResizeWidthTo(Expanded.Value ? 20f : 5f, duration, Easing.OutQuint);
            iconContainer.FadeTo(Expanded.Value ? 1f : 0f, duration, Easing.OutQuint);

            ColourInfo colour = Expanded.Value
                ? ColourInfo.GradientHorizontal(ColourProvider.Highlight1.Opacity(0.25f), ColourProvider.Highlight1.Opacity(0f))
                : ColourInfo.GradientHorizontal(ColourProvider.Background6, ColourProvider.Background5);

            triangles.FadeColour(colour, duration, Easing.OutQuint);
            glow.FadeTo(Expanded.Value ? 0.4f : 0, duration, Easing.OutQuint);
        }

        protected override void PrepareForUse()
        {
            base.PrepareForUse();

            Debug.Assert(Item != null);

            titleText.Text = (string)Item.Model;
            countText.Text = Item.NestedItemCount.ToString("N0");
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            // Move the count pill in the opposite direction to keep it pinned to the screen regardless of the X position of TopLevelContent.
            countPill.X = -TopLevelContent.X - (trailingAction?.DrawWidth ?? 0);
            if (trailingAction != null) trailingAction.X = -TopLevelContent.X - 7;
        }

        protected override void ActivateItem()
        {
            Expanded.Toggle();
            setExpanded(Expanded.Value);
        }

        public override MenuItem[] ContextMenuItems => [new MenuItem(Expanded.Value ? "그룹 접기" : "그룹 펼치기", ActivateItem)];
    }
}
