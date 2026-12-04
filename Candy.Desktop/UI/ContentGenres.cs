using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;

namespace Candy.Desktop.UI;

internal partial class ContentGenres : CompositeDrawable
{
    private readonly FillFlowContainer controls;
    private readonly Drawable[] options;

    public ContentGenres(Action<string> search)
    {
        RelativeSizeAxes = Axes.X;
        Height = 60;
        var symbol = Look.Icon(FontAwesome.Solid.Play, 9, "#E6EFE8");
        symbol.Anchor = symbol.Origin = Anchor.Centre;
        symbol.X = 1;
        var record = new Container
        {
            Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft, Size = new Vector2(24),
            Masking = true, CornerRadius = 12, BorderThickness = 1.3f, BorderColour = Look.C("#AAB4AB"),
            Children = [new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#29302C") }, symbol]
        };
        var heading = Look.Text("YouTube Music 추천곡", 22, bold: true);
        heading.X = 33;
        heading.Anchor = heading.Origin = Anchor.CentreLeft;
        controls = new FillFlowContainer
        {
            Anchor = Anchor.CentreRight, Origin = Anchor.CentreRight, AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal, Spacing = new Vector2(7, 0)
        };
        options = new[] { "Synthwave", "K-pop", "J-pop", "Lo-fi" }
            .Select(q => (Drawable)new GenreButton(q, () => search(q))).ToArray();
        controls.AddRange(options);
        InternalChildren =
        [
            record, heading, controls,
            new Box { Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft, RelativeSizeAxes = Axes.X, Height = 1, Colour = Look.C("#353D37") },
        ];
    }

    protected override void Update()
    {
        base.Update();
        options[2].Alpha = DrawWidth >= 520 ? 1 : 0;
        options[3].Alpha = DrawWidth >= 615 ? 1 : 0;
    }

    private partial class GenreButton : ClickableContainer
    {
        private readonly Box hover;

        public GenreButton(string genre, Action click)
        {
            Action = click;
            AutoSizeAxes = Axes.X;
            Height = 29;
            Masking = true;
            CornerRadius = 14.5f;
            BorderThickness = 1;
            BorderColour = Look.C("#373F39");
            var label = Look.Text(genre, 15, "#DCE3DB");
            label.Anchor = label.Origin = Anchor.CentreLeft;
            label.Margin = new MarginPadding { Horizontal = 13 };
            Children =
            [
                new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#1B201D") },
                hover = new Box { RelativeSizeAxes = Axes.Both, Colour = Look.C("#C7FA63"), Alpha = 0 },
                label
            ];
        }

        protected override bool OnHover(HoverEvent e)
        {
            hover.FadeTo(.14f, 120, Easing.OutQuint);
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hover.FadeOut(310, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }
}
