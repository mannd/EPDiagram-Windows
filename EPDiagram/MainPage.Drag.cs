using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace EPDiagram;

public sealed partial class MainPage
{
    private const double MarkDragThreshold = 6;
    private (UIElement Target, uint PointerId, Point Start, Region Region, double RowTop, double RowHeight, Mark? Mark)? dragPress;
    private LadderMarkDrag? markDrag;
    private LadderMarkCreation? markCreation;
    private bool suppressDragTap;
    private double dragStartCircleY;

    private void LadderDrag_Pressed(object sender, PointerRoutedEventArgs e)
    {
        if (mode == EditorMode.Edit)
        {
            BeginEditPointer(e);
            return;
        }

        if (dragPress.HasValue)
        {
            return;
        }

        suppressDragTap = false;
        var pointer = e.GetCurrentPoint(LadderViewport);
        if (!CanEdit || mode != EditorMode.Normal || !pointer.Properties.IsLeftButtonPressed
            || ladderDrawing.HitRow(pointer.Position) is not { } row)
        {
            return;
        }

        Mark? mark = ladderDrawing.HitMark(pointer.Position)?.Mark;
        if ((mark is not null && !ReferenceEquals(mark, diagram.Ladder.AttachedMark))
            || !LadderViewport.CapturePointer(e.Pointer))
        {
            return;
        }

        dragPress = (LadderViewport, e.Pointer.PointerId, pointer.Position, row.Region, row.Top, row.Height, mark);
    }

    private void LadderDrag_Moved(object sender, PointerRoutedEventArgs e)
    {
        if (mode == EditorMode.Edit)
        {
            MoveEditPointer(e);
            return;
        }

        if (dragPress is not { } press || press.PointerId != e.Pointer.PointerId)
        {
            return;
        }

        Point position = e.GetCurrentPoint(LadderViewport).Position;
        double dx = position.X - press.Start.X;
        double dy = position.Y - press.Start.Y;
        if (markDrag is null && markCreation is null)
        {
            if (double.Hypot(dx, dy) < MarkDragThreshold)
            {
                return;
            }

            cursorHoldTimer?.Stop();
            FlushPendingLadderTap();
            if (!CanEdit || (press.Mark is not null && !ReferenceEquals(press.Mark, diagram.Ladder.AttachedMark)))
            {
                CancelLadderDrag();
                return;
            }

            suppressDragTap = true;
            if (press.Mark is Mark mark)
            {
                bool allowVerticalOverflow = ReferenceEquals(press.Target, CursorHandle)
                    && cursorMovement == Movement.Omnidirectional;
                markDrag = new LadderMarkDrag(diagram.Ladder, mark, allowVerticalOverflow);
                dragStartCircleY = ClampCursorCircleY(cursorCircleY);
            }
            else
            {
                var start = new DiagramPoint(horizontalViewport.ToDocumentX(press.Start.X),
                    (press.Start.Y - press.RowTop) / press.RowHeight);
                markCreation = new LadderMarkCreation(diagram.Ladder, press.Region, start);
                markCreation.Apply();
                DrawLadder();
            }
        }

        if (markDrag is not null)
        {
            bool fromCursor = ReferenceEquals(press.Target, CursorHandle);
            bool horizontalCursor = fromCursor && cursorMovement == Movement.Horizontal;
            markDrag.Preview(new DiagramPoint(dx / horizontalViewport.Zoom,
                horizontalCursor ? 0 : dy / press.RowHeight));
            if (fromCursor && !horizontalCursor)
            {
                cursorCircleY = ClampCursorCircleY(dragStartCircleY + dy);
            }
        }
        else if (ladderDrawing.HitRow(position)?.Region == press.Region)
        {
            markCreation!.Preview(new DiagramPoint(horizontalViewport.ToDocumentX(position.X),
                (position.Y - press.RowTop) / press.RowHeight));
        }
        ladderDrawing.UpdateMarkGeometry(horizontalViewport);
        ScheduleIntervalRefresh();
        DrawCursor();
        e.Handled = true;
    }

    private void LadderDrag_Released(object sender, PointerRoutedEventArgs e)
    {
        if (mode == EditorMode.Edit)
        {
            ReleaseEditPointer(e);
            return;
        }

        if (dragPress is not { } press || press.PointerId != e.Pointer.PointerId)
        {
            return;
        }

        cursorHoldTimer?.Stop();
        LadderDrag_Moved(sender, e);

        LadderMarkDrag? completed = markDrag;
        LadderMarkCreation? created = markCreation;
        markDrag = null;
        markCreation = null;
        dragPress = null;
        press.Target.ReleasePointerCapture(e.Pointer);
        if (completed?.Commit(horizontalViewport.Zoom, ladderDrawing.GetRowHeight) == true)
        {
            RecordLadderEdit(completed);
        }
        else if (created is not null)
        {
            if (created.Commit(horizontalViewport.Zoom, ladderDrawing.GetRowHeight))
            {
                RecordLadderEdit(created);
            }
            else
            {
                DrawLadder();
            }
        }
    }

    private void LadderDrag_Cancelled(object sender, PointerRoutedEventArgs e)
    {
        if (selectionPress?.PointerId == e.Pointer.PointerId)
        {
            CancelEditDrag();
        }

        if (dragPress?.PointerId == e.Pointer.PointerId)
        {
            CancelLadderDrag();
        }
    }

    private void CancelLadderDrag()
    {
        cursorHoldTimer?.Stop();
        if (markCreation is { } creation)
        {
            creation.Undo();
            markCreation = null;
            DrawLadder();
        }

        if (markDrag is { } drag)
        {
            drag.Undo();
            if (ReferenceEquals(dragPress?.Target, CursorHandle) && cursorMovement == Movement.Omnidirectional)
            {
                cursorCircleY = dragStartCircleY;
            }

            markDrag = null;
            ladderDrawing.UpdateMarkGeometry(horizontalViewport);
            ScheduleIntervalRefresh();
            DrawCursor();
        }

        if (dragPress is { } press)
        {
            dragPress = null;
            press.Target.ReleasePointerCaptures();
        }
    }

    internal void PrepareForDocumentCommand()
    {
        CancelCaliperDrag();
        CancelLadderDrag();
        CancelEditDrag();
        FlushPendingLadderTap();
    }
}
