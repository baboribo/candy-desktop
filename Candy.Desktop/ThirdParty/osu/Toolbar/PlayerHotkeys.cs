// Candy's fixed desktop commands, consumed by the lazer toolbar and its native key labels.
namespace osu.Game.Input.Bindings
{
    public enum GlobalAction { Back, Forward, Search }
}

namespace osu.Game.Graphics.UserInterface
{
    using osu.Game.Input.Bindings;

    public readonly record struct Hotkey(GlobalAction? Action)
    {
        public string[] Caps => Action switch
        {
            GlobalAction.Back => ["Alt", "←"],
            GlobalAction.Forward => ["Alt", "→"],
            GlobalAction.Search => ["Ctrl", "K"],
            _ => []
        };
    }
}
