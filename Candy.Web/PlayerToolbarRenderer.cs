namespace Candy.Web;

internal sealed class PlayerToolbarRenderer : ToolStripRenderer
{
    internal static readonly Color Background = Color.FromArgb(24, 29, 26);
    internal static readonly Color Ink = Color.FromArgb(229, 234, 229);
    internal static readonly Color Accent = Color.FromArgb(198, 249, 98);
    internal static readonly Color Line = Color.FromArgb(48, 56, 48);

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Background);

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Line);
        int y = e.ToolStrip.Height - 1;
        e.Graphics.DrawLine(pen, 0, y, e.ToolStrip.Width, y);
    }

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed)) return;
        using var brush = new SolidBrush(e.Item.Pressed ? Color.FromArgb(65, 80, 52) : Color.FromArgb(49, 59, 46));
        e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? e.Item.ForeColor : Color.FromArgb(133, 144, 134);
        base.OnRenderItemText(e);
    }
}
