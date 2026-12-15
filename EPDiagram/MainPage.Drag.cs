using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace EPDiagram;

public sealed partial class MainPage
{
    private const double MarkDragThreshold = 6;
    private (uint PointerId, Point Start, double RowHeight, Mark Mark)? dragPress;
    private LadderMarkDrag? markDrag;
    private bool suppressDragTap;

    private void LadderDrag_Pressed(object sender, PointerRoutedEventArgs e)
    {
        if (dragPress.HasValue)
        {
            return;
        }

        suppressDragTap = false;
        var pointer = e.GetCurrentPoint(LadderViewport);
        if (!CanEdit || mode != EditorMode.Normal || !pointer.Properties.IsLeftButtonPressed
            || ladderDrawing.HitMark(pointer.Position) is not { } hit
            || !ReferenceEquals(hit.Mark, diagram.Ladder.AttachedMark)
            || !LadderViewport.CapturePointer(e.Pointer))
        {
            return;
        }

        dragPress = (e.Pointer.PointerId, pointer.Position, hit.RowHeight, hit.Mark);
    }

    private void LadderDrag_Moved(object sender, PointerRoutedEventArgs e)
    {
        if (dragPress is not { } press || press.PointerId != e.Pointer.PointerId)
        {
            return;
        }

        Point position = e.GetCurrentPoint(LadderViewport).Position;
        double dx = position.X - press.Start.X;
        double dy = position.Y - press.Start.Y;
        if (markDrag is null)
        {
            if (double.Hypot(dx, dy) < MarkDragThreshold)
            {
                return;
            }

            FlushPendingLadderTap();
            if (!CanEdit || !ReferenceEquals(press.Mark, diagram.Ladder.AttachedMark))
            {
                CancelLadderDrag();
                return;
            }

            markDrag = new LadderMarkDrag(diagram.Ladder, press.Mark);
            suppressDragTap = true;
        }

        markDrag.Preview(new DiagramPoint(dx / horizontalViewport.Zoom, dy / press.RowHeight));
        ladderDrawing.UpdateMarkGeometry(horizontalViewport.Zoom, horizontalViewport.DocumentOffset);
        e.Handled = true;
    }

    private void LadderDrag_Released(object sender, PointerRoutedEventArgs e)
    {
        if (dragPress is not { } press || press.PointerId != e.Pointer.PointerId)
        {
            return;
        }

        if (markDrag is not null)
        {
            LadderDrag_Moved(sender, e);
        }

        LadderMarkDrag? completed = markDrag;
        markDrag = null;
        dragPress = null;
        LadderViewport.ReleasePointerCapture(e.Pointer);
        if (completed?.Commit() == true)
        {
            RecordLadderEdit(completed);
        }
    }

    private void LadderDrag_Cancelled(object sender, PointerRoutedEventArgs e)
    {
        if (dragPress?.PointerId == e.Pointer.PointerId)
        {
            CancelLadderDrag();
        }
    }

    private void CancelLadderDrag()
    {
        if (markDrag is { } drag)
        {
            drag.Undo();
            markDrag = null;
            ladderDrawing.UpdateMarkGeometry(horizontalViewport.Zoom, horizontalViewport.DocumentOffset);
        }

        if (dragPress.HasValue)
        {
            dragPress = null;
            LadderViewport.ReleasePointerCaptures();
        }
    }

    internal void PrepareForDocumentCommand()
    {
        CancelLadderDrag();
        FlushPendingLadderTap();
    }
}
