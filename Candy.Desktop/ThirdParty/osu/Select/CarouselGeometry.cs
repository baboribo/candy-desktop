// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See THIRD-PARTY-NOTICES.md in the Candy distribution.
// Source: ppy/osu@78282ec7ff692bc06498313a341cb7b300f349b6 osu.Game/Graphics/Carousel/Carousel.cs
// Candy adaptation: Extracted geometry from Carousel.GetPanelXOffset and offsetX. The framework scroll viewport has no bleed because the Candy toolbar and transport are opaque.

using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osuTK;

namespace osu.Game.Graphics.Carousel
{
    public static class CarouselGeometry
    {
        public static float GetPanelXOffset(ScrollContainer<Drawable> scroll, Drawable panel)
        {
            float visibleHalfHeight = scroll.DrawHeight / 2;
            if (visibleHalfHeight <= 0) return 0;
            Vector2 posInScroll = scroll.ToLocalSpace(panel.ScreenSpaceDrawQuad.Centre);
            float dist = Math.Abs(1f - posInScroll.Y / visibleHalfHeight);

            return offsetX(dist, visibleHalfHeight);
        }

        /// <summary>
        /// Computes the x-offset of currently visible items. Makes the carousel appear round.
        /// </summary>
        /// <param name="dist">
        /// Vertical distance from the center of the carousel container
        /// ranging from -1 to 1.
        /// </param>
        /// <param name="halfHeight">Half the height of the carousel container.</param>
        private static float offsetX(float dist, float halfHeight)
        {
            // The radius of the circle the carousel moves on.
            const float circle_radius = 3;
            float discriminant = MathF.Max(0, circle_radius * circle_radius - dist * dist);
            return (circle_radius - MathF.Sqrt(discriminant)) * halfHeight;
        }

    }
}
