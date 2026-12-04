using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;

namespace Candy.Desktop.UI;

/// <summary>Music actions use lazer's sheared footer control and its original hit target, icon grid and feedback.</summary>
internal partial class ContentButton : ShearedButtonWithIcon
{
    public ContentButton(string text, IconUsage icon, Action action, bool primary)
    {
        Action = action;
        IconSize = new Vector2(13);
        ButtonContent.Padding = new osu.Framework.Graphics.MarginPadding { Horizontal = 9 };
        DarkerColour = Look.C(primary ? "#FB76B0" : "#493345");
        LighterColour = Look.C(primary ? "#FFD3E9" : "#906780");
        TextColour = Look.C(primary ? "#321A29" : Look.Light);
        UpdateLabel(text, icon);
    }

    public void UpdateLabel(string text, IconUsage icon)
    {
        Text = TooltipText = text;
        Icon = icon;
    }
}
