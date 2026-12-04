// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// From Screens/Select/SongSelect.cs, Background reveal region. The player keeps a dedicated
// pointer surface behind the title and carousel so their own actions retain input priority.
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Framework.Input.StateChanges;
using osu.Framework.Threading;
using osuTK.Input;

namespace osu.Game.Screens.Select;

internal partial class BackgroundReveal(Container mainContent) : Drawable
{
    private ScheduledDelegate? reveal;
    private bool revealed;

    protected override bool OnMouseDown(MouseDownEvent e)
    {
        if (e.Button != MouseButton.Left || e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
            return false;

        reveal?.Cancel();
        reveal = Scheduler.AddDelayed(() =>
        {
            if (!IsHovered || GetContainingInputManager()?.DraggedDrawable != null) return;
            revealed = true;
            mainContent.ResizeWidthTo(1.2f, 600, Easing.OutQuint);
            mainContent.ScaleTo(1.2f, 600, Easing.OutQuint);
            mainContent.FadeOut(200, Easing.OutQuint);
        }, 200);
        return true;
    }

    protected override void OnMouseUp(MouseUpEvent e)
    {
        if (e.Button == MouseButton.Left) restore();
        base.OnMouseUp(e);
    }

    protected override void OnHoverLost(HoverLostEvent e)
    {
        restore();
        base.OnHoverLost(e);
    }

    private void restore()
    {
        reveal?.Cancel();
        reveal = null;
        if (!revealed) return;
        revealed = false;
        mainContent.ResizeWidthTo(1f, 500, Easing.OutQuint);
        mainContent.ScaleTo(1, 500, Easing.OutQuint);
        mainContent.FadeIn(500, Easing.OutQuint);
    }
}
