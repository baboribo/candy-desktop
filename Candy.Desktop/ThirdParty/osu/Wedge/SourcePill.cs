// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// Port of Beatmaps/Drawables/BeatmapSetOnlineStatusPill.cs. Candy displays the track provider.
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;

namespace osu.Game.Screens.Select;

internal partial class SourcePill : CircularContainer
{
    private readonly Box background;
    private readonly OsuSpriteText statusText;
    public float TextSize { init => statusText.Font = statusText.Font.With(size: value); }
    public MarginPadding TextPadding { init => statusText.Padding = value; }

    public SourcePill()
    {
        AutoSizeAxes = Axes.Both;
        Masking = true;
        Children = [
            background = new Box { RelativeSizeAxes = Axes.Both },
            statusText = new OsuSpriteText
            {
                Anchor = Anchor.Centre, Origin = Anchor.Centre,
                Font = OsuFont.GetFont(weight: FontWeight.Bold), Colour = Colour4.Black
            }
        ];
    }

    public void SetSource(bool online)
    {
        statusText.Text = online ? "YouTube Music" : "Candy 오리지널";
        if (Height > 0) { AutoSizeDuration = 400; AutoSizeEasing = Easing.OutQuint; }
        background.FadeColour(online ? Colour4.FromHex("ff99cc") : Colour4.FromHex("99ddff"), 400, Easing.OutQuint);
    }
}
