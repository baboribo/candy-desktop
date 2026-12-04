using osu.Framework.Graphics;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Game.Overlays.BeatmapListing;

namespace Candy.Desktop.UI;

// The osu! beatmap-listing filter row supplies its grid, typography, tab flow and active/hover states.
// Candy provides a YouTube Music query for each tab.
internal partial class ContentGenres : BeatmapSearchFilterRow<string>
{
    private readonly Action<string> search;

    public ContentGenres(Action<string> search) : base("장르 검색") => this.search = search;

    protected override Drawable CreateFilter() => new GenreFilter(tag => search(tag));

    private partial class GenreFilter : BeatmapSearchFilter
    {
        private readonly Action<string> search;

        public GenreFilter(Action<string> search)
        {
            this.search = search;
            foreach (string tag in new[] { "K-pop", "J-pop", "Synthwave", "Lo-fi" })
                AddItem(tag);
        }

        protected override TabItem<string> CreateTabItem(string value) => new GenreTab(value, search);
    }

    private partial class GenreTab(string tag, Action<string> search) : FilterTabItem<string>(tag)
    {
        protected override bool OnClick(ClickEvent e)
        {
            base.OnClick(e);
            search(Value);
            return true;
        }
    }
}
