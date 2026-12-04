using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace Candy.Web;

internal sealed class PlayerToolbarRenderer : ToolStripRenderer, IDisposable
{
    // osu!lazer's Pink / PinkLight highlights sit above its hue-related dark overlay shades.
    internal static Color Background => SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(28, 23, 29);
    internal static Color Surface => SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(48, 38, 47);
    internal static Color Ink => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(255, 247, 252);
    internal static Color Accent => SystemInformation.HighContrast ? SystemColors.Highlight : Color.FromArgb(255, 102, 170);
    internal static Color AccentText => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(255, 167, 211);
    private static Color Line => SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(87, 68, 82);

    private readonly Dictionary<ToolStripItem, Highlight> highlights = [];
    private readonly System.Windows.Forms.Timer frames = new() { Interval = 16 };

    public PlayerToolbarRenderer() => frames.Tick += (_, _) =>
    {
        bool moving = false;
        foreach (var (item, highlight) in highlights)
        {
            if (!highlight.Moving) continue;
            item.Invalidate();
            moving = true;
        }
        if (!moving)
        {
            frames.Stop();
            foreach (ToolStripItem item in highlights.Keys) item.Invalidate();
        }
    };

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Background);

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(Line);
        int y = e.ToolStrip.Height - 1;
        e.Graphics.DrawLine(pen, 0, y, e.ToolStrip.Width, y);
    }

    protected override void OnRenderLabelBackground(ToolStripItemRenderEventArgs e)
    {
        int inset = Math.Max(4, e.Item.Height / 4);
        using var ink = new SolidBrush(Accent);
        e.Graphics.FillRectangle(ink, 1, inset, Math.Max(2, e.Item.Height / 12), e.Item.Height - 2 * inset);
    }

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
    {
        var button = e.Item;
        bool primary = button.Alignment == ToolStripItemAlignment.Right;
        float target = !button.Enabled ? 0 : button.Pressed ? 1 : button.Selected ? .62f : 0;
        float amount = target;
        if (SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast)
        {
            if (!highlights.TryGetValue(button, out var highlight))
                highlights[button] = highlight = new Highlight();
            if (highlight.Target != target)
            {
                highlight.Set(target);
                frames.Start();
            }
            amount = highlight.Value;
        }
        if (!primary && amount <= 0) return;

        var bounds = new RectangleF(1, 1, button.Width - 2, button.Height - 2);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        using var path = new GraphicsPath();
        float radius = Math.Min(bounds.Height / 2, Math.Max(4, bounds.Height / 5));
        path.AddRoundedRectangle(bounds, new SizeF(radius, radius));
        var oldMode = e.Graphics.SmoothingMode;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (primary)
        {
            using var baseFill = new SolidBrush(Surface);
            e.Graphics.FillPath(baseFill, path);
        }
        if (amount > 0)
        {
            using var glow = new SolidBrush(SystemInformation.HighContrast ? SystemColors.Highlight
                : Color.FromArgb((int)(92 * amount), 255, 181, 219));
            e.Graphics.FillPath(glow, path);
        }
        e.Graphics.SmoothingMode = oldMode;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? (SystemInformation.HighContrast ? SystemColors.GrayText : Color.FromArgb(173, 150, 168))
            : SystemInformation.HighContrast && (e.Item.Selected || e.Item.Pressed) ? SystemColors.HighlightText : e.Item.ForeColor;
        base.OnRenderItemText(e);
    }

    public void Dispose() => frames.Dispose();

    private sealed class Highlight
    {
        private long start;
        private float from;
        private double duration;
        public float Target { get; private set; }
        private double Elapsed => Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        public bool Moving => duration > 0 && Elapsed < duration;
        public float Value => !Moving ? Target : (float)(Target + (from - Target) * Math.Pow(1 - Elapsed / duration, 5));

        public void Set(float target)
        {
            from = Value;
            Target = target;
            start = Stopwatch.GetTimestamp();
            duration = target >= 1 ? 50 : target > from ? 300 : 200;
        }
    }
}
