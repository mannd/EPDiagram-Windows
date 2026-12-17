using EPDiagram.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace EPDiagram;

public sealed partial class MainPage
{
    private readonly HashSet<Mark> editMarks = [];
    private readonly HashSet<Region> editRegions = [];
    private (uint PointerId, Point Start)? selectionPress;
    private Mark[]? selectionBeforeDrag;
    private Region[]? regionsBeforeDrag;
    private LadderSelectionMove? selectionMove;

    private void EnterEdit_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit)
        {
            PrepareForDocumentCommand();
            SetEditorMode(EditorMode.Edit);
            DrawLadder();
        }
    }

    private void ExitMode_Click(object sender, RoutedEventArgs e)
    {
        PrepareForDocumentCommand();
        SetEditorMode(EditorMode.Normal);
        DrawLadder();
    }

    private void SetEditorMode(EditorMode next)
    {
        CancelCaliperDrag();
        mode = next;
        editMarks.Clear();
        editRegions.Clear();
        ClearConnectSelection();
        SelectionBox.Visibility = Visibility.Collapsed;
        MoveSelectionButton.IsChecked = false;
        RotationToolbar.Visibility = Visibility.Collapsed;
        ModeButtons.Visibility = next == EditorMode.Normal ? Visibility.Visible : Visibility.Collapsed;
        EditToolbar.Visibility = next == EditorMode.Edit ? Visibility.Visible : Visibility.Collapsed;
        ConnectToolbar.Visibility = next == EditorMode.Connect ? Visibility.Visible : Visibility.Collapsed;
        CalibrationToolbar.Visibility = CalibrationOverlay.Visibility =
            next == EditorMode.Calibrate ? Visibility.Visible : Visibility.Collapsed;
        LadderViewport.IsDoubleTapEnabled = next != EditorMode.Connect;
        UpdateSelectionCommands();
    }

    private void ToggleEditMark(Mark mark, Region region)
    {
        if (!CanEdit)
        {
            return;
        }

        if (!editMarks.Add(mark))
        {
            editMarks.Remove(mark);
            editRegions.Remove(region);
        }

        RefreshSelection();
    }

    private void ToggleEditRegion(Region region)
    {
        if (!CanEdit)
        {
            return;
        }

        if (editRegions.Remove(region))
        {
            editMarks.ExceptWith(region.Marks);
        }
        else
        {
            editRegions.Add(region);
            editMarks.UnionWith(region.Marks);
        }

        RefreshSelection();
    }

    private void SelectAllMarks_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit && mode == EditorMode.Edit)
        {
            PrepareForDocumentCommand();
            editMarks.UnionWith(diagram.Ladder.AllMarks());
            RefreshSelection();
        }
    }

    private void ClearSelection_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit && mode == EditorMode.Edit)
        {
            PrepareForDocumentCommand();
            editMarks.Clear();
            editRegions.Clear();
            RefreshSelection();
        }
    }

    private void DeleteSelectedMarks_Click(object sender, RoutedEventArgs e)
    {
        PrepareForDocumentCommand();
        DeleteEditMarks(editMarks);
    }

    private void DeleteEditMarks(IEnumerable<Mark> marks)
    {
        if (!CanEdit || mode != EditorMode.Edit)
        {
            return;
        }

        Mark[] live = marks.Where(mark => ReferenceEquals(diagram.Ladder.Lookup(mark.Id), mark)).ToArray();
        if (live.Length > 0)
        {
            var edit = new LadderSelectionDelete(diagram.Ladder, live);
            editMarks.ExceptWith(live);
            editRegions.Clear();
            RecordLadderEdit(edit);
        }
    }

    private void BeginEditPointer(PointerRoutedEventArgs e)
    {
        if (selectionPress.HasValue)
        {
            return;
        }

        suppressDragTap = false;
        var pointer = e.GetCurrentPoint(LadderViewport);
        if (CanEdit && pointer.Properties.IsLeftButtonPressed && ladderDrawing.HitRow(pointer.Position) is not null
            && LadderViewport.CapturePointer(e.Pointer))
        {
            selectionPress = (e.Pointer.PointerId, pointer.Position);
        }
    }

    private void MoveEditPointer(PointerRoutedEventArgs e)
    {
        if (selectionPress is not { } press || e.Pointer.PointerId != press.PointerId)
        {
            return;
        }

        Point position = e.GetCurrentPoint(LadderViewport).Position;
        if (!suppressDragTap)
        {
            if (double.Hypot(position.X - press.Start.X, position.Y - press.Start.Y) < MarkDragThreshold)
            {
                return;
            }

            FlushPendingLadderTap();
            suppressDragTap = true;
            selectionBeforeDrag = editMarks.ToArray();
            regionsBeforeDrag = editRegions.ToArray();
            if (MoveSelectionButton.IsChecked == true && editMarks.Count > 0)
            {
                selectionMove = new LadderSelectionMove(diagram.Ladder, editMarks);
            }
        }

        if (selectionMove is not null)
        {
            selectionMove.Preview((position.X - press.Start.X) / horizontalViewport.Zoom);
            ladderDrawing.UpdateMarkGeometry(horizontalViewport);
            ScheduleIntervalRefresh();
        }
        else
        {
            UpdateSelectionBox(press.Start, position);
        }

        e.Handled = true;
    }

    private void UpdateSelectionBox(Point start, Point position)
    {
        double endX = Math.Clamp(position.X, horizontalViewport.GutterWidth, LadderViewport.ActualWidth);
        double endY = Math.Clamp(position.Y, 0, LadderViewport.ActualHeight);
        double left = Math.Min(start.X, endX);
        double right = Math.Max(start.X, endX);
        double top = Math.Min(start.Y, endY);
        double bottom = Math.Max(start.Y, endY);
        Canvas.SetLeft(SelectionBox, left);
        Canvas.SetTop(SelectionBox, top);
        SelectionBox.Width = right - left;
        SelectionBox.Height = bottom - top;
        SelectionBox.Visibility = Visibility.Visible;

        double minX = horizontalViewport.ToDocumentX(left);
        double maxX = horizontalViewport.ToDocumentX(right);
        var found = ladderDrawing.RowsIntersecting(top, bottom).SelectMany(region => region.Marks)
            .Where(mark => Math.Max(mark.Segment.Proximal.X, mark.Segment.Distal.X) >= minX
                && Math.Min(mark.Segment.Proximal.X, mark.Segment.Distal.X) <= maxX)
            .ToHashSet();
        if (editRegions.Count > 0 || !editMarks.SetEquals(found))
        {
            editRegions.Clear();
            editMarks.Clear();
            editMarks.UnionWith(found);
            RefreshSelection();
        }
    }

    private void ReleaseEditPointer(PointerRoutedEventArgs e)
    {
        if (selectionPress?.PointerId != e.Pointer.PointerId)
        {
            return;
        }

        MoveEditPointer(e);
        var completed = selectionMove;
        ClearEditDrag();
        LadderViewport.ReleasePointerCapture(e.Pointer);
        if (completed?.Commit() == true)
        {
            RecordLadderEdit(completed);
        }
    }

    private void CancelEditDrag()
    {
        if (!selectionPress.HasValue)
        {
            return;
        }

        selectionMove?.Undo();
        if (selectionBeforeDrag is not null && regionsBeforeDrag is not null)
        {
            editMarks.Clear();
            editMarks.UnionWith(selectionBeforeDrag);
            editRegions.Clear();
            editRegions.UnionWith(regionsBeforeDrag);
        }

        ClearEditDrag();
        LadderViewport.ReleasePointerCaptures();
        RefreshSelection();
    }

    private void ClearEditDrag()
    {
        selectionPress = null;
        selectionMove = null;
        selectionBeforeDrag = null;
        regionsBeforeDrag = null;
        SelectionBox.Visibility = Visibility.Collapsed;
    }

    private void RefreshSelection()
    {
        DrawLadder();
        UpdateSelectionCommands();
    }

    private void UpdateSelectionCommands()
    {
        bool enabled = CanEdit && mode == EditorMode.Edit;
        editMarks.RemoveWhere(mark => !ReferenceEquals(diagram.Ladder.Lookup(mark.Id), mark));
        bool hasMarks = editMarks.Count > 0;
        SelectAllMarksMenuItem.IsEnabled = enabled;
        DeleteSelectedMarksMenuItem.IsEnabled = DeleteSelectionButton.IsEnabled = enabled && hasMarks;
        ClearSelectionButton.IsEnabled = enabled && (hasMarks || editRegions.Count > 0);
        MoveSelectionButton.IsEnabled = enabled && hasMarks;
        if (!hasMarks)
        {
            MoveSelectionButton.IsChecked = false;
        }
    }
}
