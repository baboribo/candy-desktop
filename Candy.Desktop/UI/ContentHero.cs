using Candy.Desktop.Logic;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osuTK;

namespace Candy.Desktop.UI;

internal partial class ContentHero : CompositeDrawable
{
    private readonly MusicSession session;
    private readonly ContentButton play;
    private readonly Sprite art;

    public ContentHero(MusicSession session, TextureStore textures)
    {
        this.session = session;
        RelativeSizeAxes = Axes.X;
        Height = 261;
        Masking = true;
        CornerRadius = 7;
        var artist = Look.Text("Candy Sound System", 19, "#EFF2E9", true);
        artist.Position = new Vector2(28, 176);

        var series = Look.Text("CANDY ORIGINAL MIX", 13, "#C7FA63", true);
        series.Position = new Vector2(52, 21);
        var wave = new Container
        {
            Position = new Vector2(29, 23), Size = new Vector2(20, 11),
        };
        foreach ((float x, float h) in new[] { (0f, 4f), (3.7f, 8f), (7.4f, 11f), (11.1f, 7f), (14.8f, 3f) })
            wave.Add(new Box { Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, X = x, Size = new Vector2(2.4f, h), Colour = Look.C("#C7FA63") });

        play = new ContentButton("믹스 재생", FontAwesome.Solid.Play, playMix, true)
        {
            Position = new Vector2(28, 211), Size = new Vector2(136, 38),
        };
        string length = $"{session.Catalog.Count} TRACKS";
        var mixSize = Look.Text(length, 13, "#D1D7C9", true);
        mixSize.Position = new Vector2(180, 222);

        InternalChildren =
        [
            new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#1B251B") },
            art = new Sprite
            {
                RelativeSizeAxes = Axes.Both, FillMode = FillMode.Fill, Anchor = Anchor.Centre, Origin = Anchor.Centre,
                Texture = textures.Get("hero")
            },
            new Box
            {
                RelativeSizeAxes = Axes.Both, Width = 0.61f,
                Colour = ColourInfo.GradientHorizontal(Look.C("#09110EFF"), Look.C("#09110E00"))
            },
            wave, series,
            heroWord("NIGHT", 34), heroWord("DRIVE", 99),
            artist, play, mixSize,
        ];
    }

    private static SpriteText heroWord(string text, float y)
    {
        var word = Look.Text(text, 77, "#F5F8EE", true, true);
        word.Position = new Vector2(24, y);
        word.Spacing = new Vector2(-2.4f, 0);
        word.Scale = new Vector2(1.02f, 1f);
        return word;
    }

    private void playMix()
    {
        if (session.Catalog.Count == 0) return;
        if (isMixSelected())
            session.TogglePlayback();
        else
            session.Play(session.Catalog[0], session.Catalog);
    }

    private bool isMixSelected()
    {
        if (session.Current?.Id != session.Catalog.FirstOrDefault()?.Id) return false;
        return session.Queue.Select(song => song.Id).SequenceEqual(session.Catalog.Skip(1).Select(song => song.Id));
    }

    public void RefreshState()
    {
        bool currentMix = isMixSelected();
        play.UpdateLabel(currentMix && session.IsPlaying ? "일시 정지" : "믹스 재생", currentMix && session.IsPlaying ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play);
    }

    protected override bool OnHover(HoverEvent e)
    {
        art.ScaleTo(1.025f, 700, Easing.OutQuint);
        return false;
    }

    protected override void OnHoverLost(HoverLostEvent e)
    {
        art.ScaleTo(1f, 900, Easing.OutQuint);
        base.OnHoverLost(e);
    }
}

internal partial class ContentButton : ClickableContainer, IHasTooltip
{
    private readonly SpriteText label;
    private readonly SpriteIcon icon;
    private readonly Box feedback;

    public LocalisableString TooltipText { get; private set; }

    public ContentButton(string text, IconUsage iconUsage, Action action, bool primary)
    {
        Action = action;
        TooltipText = text;
        Masking = true;
        CornerRadius = 4;
        string ink = primary ? "#182014" : "#D8DFD7";
        icon = Look.Icon(iconUsage, 13, ink);
        label = Look.Text(text, 16, ink, true);
        icon.Anchor = icon.Origin = label.Anchor = label.Origin = Anchor.CentreLeft;
        Children =
        [
            new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C(primary ? "#C7FA63" : "#29302D") },
            feedback = new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#FFFFFF"), Alpha = 0 },
            new FillFlowContainer
            {
                Anchor = Anchor.Centre, Origin = Anchor.Centre, Direction = FillDirection.Horizontal,
                Spacing = new Vector2(9, 0), AutoSizeAxes = Axes.Both, Children = [icon, label]
            }
        ];
    }

    public void UpdateLabel(string text, IconUsage iconUsage)
    {
        label.Text = text;
        icon.Icon = iconUsage;
        TooltipText = text;
    }

    protected override bool OnHover(HoverEvent e)
    {
        feedback.FadeTo(0.14f, 100, Easing.OutQuint);
        return true;
    }

    protected override void OnHoverLost(HoverLostEvent e)
    {
        feedback.FadeOut(350, Easing.OutQuint);
        base.OnHoverLost(e);
    }

    protected override bool OnClick(ClickEvent e)
    {
        feedback.FadeTo(.32f).FadeTo(.14f, 300, Easing.OutQuint);
        return base.OnClick(e);
    }
}
