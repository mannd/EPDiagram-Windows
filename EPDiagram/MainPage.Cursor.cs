using EPDiagram.Core.Models;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace EPDiagram;

public sealed partial class MainPage
{
    private const double CursorCircleDiameter = 36;
    private Movement cursorMovement = Movement.Horizontal;
    private DispatcherQueueTimer? cursorHoldTimer;
    private double cursorCircleY;

    private void DrawCursor()
    {
        if (CursorOverlay is null)
        {
            return;
        }

        CursorClip.Rect = new Rect(0, 0, DocumentLayout.ActualWidth, DocumentLayout.ActualHeight);
        if (mode != EditorMode.Normal || diagram.Ladder.AttachedMark is not Mark mark
            || ladderDrawing.GetAttachedAnchor() is not { } anchor)
        {
            CursorLine.Visibility = CursorCircle.Visibility = CursorHandle.Visibility = Visibility.Collapsed;
            return;
        }

        double x = mark.GetAnchorPosition().X * horizontalViewport.Zoom - horizontalViewport.DocumentOffset;
        double imageHeight = ImageRow.ActualHeight;
        double endY = imageHeight + PanelDivider.ActualHeight
            + (x < horizontalViewport.GutterWidth ? anchor.AnchorY - mark.GetAnchorPosition().Y * anchor.Height : anchor.AnchorY);
        Canvas.SetLeft(CursorLine, x);
        CursorLine.Y2 = endY;
        CursorLine.Visibility = Visibility.Visible;

        bool isOmnidirectional = cursorMovement == Movement.Omnidirectional;
        double circleRadius = CursorCircleDiameter / 2;
        Canvas.SetLeft(CursorCircle, x - circleRadius);
        Canvas.SetTop(CursorCircle, ClampCursorCircleY(cursorCircleY) - circleRadius);
        CursorCircle.Visibility = isOmnidirectional ? Visibility.Visible : Visibility.Collapsed;

        CursorHandle.Width = isOmnidirectional ? CursorCircleDiameter : 20;
        CursorHandle.Height = imageHeight;
        Canvas.SetLeft(CursorHandle, x - CursorHandle.Width / 2);
        CursorHandle.Visibility = Visibility.Visible;
    }

    private double ClampCursorCircleY(double y)
    {
        double imageHeight = ImageRow.ActualHeight;
        double inset = Math.Min(CursorCircleDiameter / 2, imageHeight / 2);
        return Math.Clamp(y, inset, imageHeight - inset);
    }

    private void EcgViewport_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (!CanEdit || mode != EditorMode.Normal
            || RotationToolbar.Visibility == Visibility.Visible)
        {
            return;
        }

        FlushPendingLadderTap();
        Ladder ladder = diagram.Ladder;
        double x = horizontalViewport.ToDocumentX(e.GetPosition(EcgViewport).X);
        if ((x >= 0 || ladder.AttachedMark is not null) && (ladder.ActiveRegion ?? ladder.FirstRegion) is Region region)
        {
            ApplyTap(LadderTap.OnImage(ladder, region, x));
            e.Handled = true;
        }
    }

    private void Cursor_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (CanEdit && mode == EditorMode.Normal && !suppressDragTap
            && diagram.Ladder.AttachedMark is Mark mark && ladderDrawing.GetAttachedAnchor() is { } anchor)
        {
            FlushPendingLadderTap();
            if (ReferenceEquals(mark, diagram.Ladder.AttachedMark))
            {
                QueueLadderTap(anchor.Region, mark, mark.GetAnchorPosition().X);
                e.Handled = true;
            }
        }
    }

    private void Cursor_Pressed(object sender, PointerRoutedEventArgs e)
    {
        if (dragPress.HasValue)
        {
            return;
        }

        suppressDragTap = false;
        var pointer = e.GetCurrentPoint(LadderViewport);
        if (!CanEdit || mode != EditorMode.Normal || !pointer.Properties.IsLeftButtonPressed
            || diagram.Ladder.AttachedMark is not Mark mark || ladderDrawing.GetAttachedAnchor() is not { } anchor
            || !CursorHandle.CapturePointer(e.Pointer))
        {
            return;
        }

        dragPress = (CursorHandle, e.Pointer.PointerId, pointer.Position, anchor.Region, 0, anchor.Height, mark);
        cursorHoldTimer ??= CreateCursorHoldTimer();
        cursorHoldTimer.Start();
    }

    private DispatcherQueueTimer CreateCursorHoldTimer()
    {
        DispatcherQueueTimer timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(550);
        timer.IsRepeating = false;
        timer.Tick += CursorHold_Tick;
        return timer;
    }

    private void CursorHold_Tick(DispatcherQueueTimer sender, object args)
    {
        if (dragPress is { } press && ReferenceEquals(press.Target, CursorHandle)
            && markDrag is null && CanEdit)
        {
            cursorMovement = cursorMovement == Movement.Horizontal ? Movement.Omnidirectional : Movement.Horizontal;
            cursorCircleY = press.Start.Y + ImageRow.ActualHeight + PanelDivider.ActualHeight;
            suppressDragTap = true;
            DrawCursor();
        }
    }
}
