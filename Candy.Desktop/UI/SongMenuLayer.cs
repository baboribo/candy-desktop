using osu.Framework.Graphics;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.UserInterface;

namespace Candy.Desktop.UI;

internal partial class SongMenuLayer : ContextMenuContainer
{
    protected override Menu CreateMenu() => new SongMenu();

    private partial class SongMenu : BasicMenu
    {
        public SongMenu() : base(Direction.Vertical)
        {
            BackgroundColour = Look.C("#272B28");
            Masking = true;
            CornerRadius = 5;
        }

        protected override DrawableMenuItem CreateDrawableMenuItem(MenuItem item) => new Option(item);

        private partial class Option : BasicDrawableMenuItem
        {
            public Option(MenuItem item) : base(item)
            {
                BackgroundColour = Look.C("#272B28");
                BackgroundColourHover = Look.C("#3A4632");
                ForegroundColourHover = Look.C(Look.Lime);
            }

            protected override Drawable CreateContent()
            {
                var label = Look.Text("", 17);
                label.Anchor = label.Origin = Anchor.CentreLeft;
                label.Padding = new MarginPadding { Horizontal = 15, Vertical = 8 };
                return label;
            }
        }
    }
}
