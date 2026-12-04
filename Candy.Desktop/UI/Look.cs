using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osuTK;
using osu.Game.Overlays;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;

namespace Candy.Desktop.UI;

public static class Look
{
    public static readonly OverlayColourProvider Plum = new(OverlayColourScheme.Plum);
    public static readonly OverlayColourProvider PinkTheme = new(OverlayColourScheme.Pink);
    public const string Ink = "#1C171D";
    public const string Panel = "#30262F";
    public const string Line = "#574452";
    public const string Light = "#FFF7FC";
    public const string Muted = "#C1AFBF";
    public const string Pink = "#FF66AB";

    public static Colour4 C(string hex) => Colour4.FromHex(hex);
    public static SpriteText Text(string text, float size, string color = Light, bool bold = false, bool italic = false) => new OsuSpriteText()
    {
        Text = text, Colour = C(color),
        Font = OsuFont.GetFont(size: size, weight: bold ? FontWeight.Bold : FontWeight.Regular, italics: italic),
        UseFullGlyphHeight = true,
    };
    public static SpriteIcon Icon(IconUsage icon, float size, string color = Light) =>
        new() { Icon = icon, Size = new Vector2(size), Colour = C(color) };
    public static Box Fill(string color) => new() { RelativeSizeAxes = Axes.Both, Colour = C(color) };
}

public partial class IconControl : ClickableContainer, IHasTooltip
{
    private readonly Box hover;
    private readonly SpriteIcon glyph;
    public LocalisableString TooltipText { get; set; }
    public IconUsage Glyph { set => glyph.Icon = value; }
    public string Tint { set => glyph.Colour = Look.C(value); }

    public IconControl(IconUsage icon, string hint, Action action, float box = 34, float glyphSize = 14, bool primary = false)
    {
        Size = new Vector2(box);
        Masking = true;
        CornerRadius = box / 2;
        TooltipText = hint;
        Action = action;
        if (primary) Add(Look.Fill(Look.Pink));
        Add(hover = Look.Fill("#FFFFFF"));
        hover.Alpha = 0;
        Add(glyph = Look.Icon(icon, glyphSize, primary ? Look.Ink : Look.Muted));
        glyph.Anchor = glyph.Origin = Anchor.Centre;
    }
    protected override bool OnHover(HoverEvent e) { hover.FadeTo(.12f, 120); glyph.ScaleTo(1.1f, 180, Easing.OutQuint); return true; }
    protected override void OnHoverLost(HoverLostEvent e) { hover.FadeOut(150); glyph.ScaleTo(1, 160, Easing.OutQuint); }
    protected override bool OnMouseDown(MouseDownEvent e) { glyph.ScaleTo(.82f, 80, Easing.Out); return base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseUpEvent e) { glyph.ScaleTo(IsHovered ? 1.1f : 1, 230, Easing.OutElastic); base.OnMouseUp(e); }
}
