using System.Runtime.InteropServices;
using EPDiagram.Core.Models;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace EPDiagram;

public sealed partial class MainPage
{
    private enum EditorMode { Normal, Edit, Connect, Calibrate }

    private EditorMode mode = EditorMode.Normal;
    private readonly Stack<ILadderEdit> undoEdits = new();
    private readonly Stack<ILadderEdit> redoEdits = new();
    private ILadderEdit? savedEdit;
    private DispatcherQueueTimer? ladderTapTimer;
    private (Region Region, Mark? Mark, double DocumentX)? pendingLadderTap;

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    private ILadderEdit? CurrentEdit => undoEdits.TryPeek(out var edit) ? edit : null;

    private bool CanEdit => !IsFileOperationInProgress && !owner.IsClosing
        && !owner.OwnerApp.IsGlobalFileOperationInProgress;

    private void TapLadderLabel(Region region)
    {
        FlushPendingLadderTap();
        if (mode == EditorMode.Edit)
        {
            ToggleEditRegion(region);
        }
        else if (mode == EditorMode.Normal)
        {
            ApplyTap(new LadderTap(diagram.Ladder, region));
        }
    }

    private void LadderViewport_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (!CanEdit || mode == EditorMode.Calibrate || suppressDragTap)
        {
            return;
        }

        var position = e.GetPosition(LadderViewport);
        if (mode == EditorMode.Connect)
        {
            TapToConnect(position);
            e.Handled = true;
            return;
        }

        FlushPendingLadderTap();
        var hit = ladderDrawing.HitMark(position);
        Region? region = hit?.Region ?? ladderDrawing.HitRegion(position);
        if (region is null)
        {
            return;
        }

        QueueLadderTap(region, hit?.Mark, horizontalViewport.ToDocumentX(position.X));
        e.Handled = true;
    }

    private void QueueLadderTap(Region region, Mark? mark, double documentX)
    {
        // WinUI raises Tapped for the first tap of a DoubleTapped gesture.
        pendingLadderTap = (region, mark, documentX);
        if (ladderTapTimer is null)
        {
            ladderTapTimer = DispatcherQueue.CreateTimer();
            ladderTapTimer.IsRepeating = false;
            ladderTapTimer.Tick += (_, _) => FlushPendingLadderTap();
        }

        ladderTapTimer.Interval = TimeSpan.FromMilliseconds(GetDoubleClickTime());
        ladderTapTimer.Start();
    }

    private void LadderViewport_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (!suppressDragTap && pendingLadderTap is { } tap)
        {
            pendingLadderTap = null;
            ladderTapTimer?.Stop();
            if (mode == EditorMode.Edit && CanEdit)
            {
                if (tap.Mark is Mark mark)
                {
                    DeleteEditMarks(new[] { mark });
                }
            }
            else
            {
                ApplyTap(LadderTap.DoubleTap(diagram.Ladder, tap.Region, tap.Mark, tap.DocumentX));
            }
            e.Handled = true;
        }
    }

    internal void FlushPendingLadderTap()
    {
        if (pendingLadderTap is { } tap)
        {
            pendingLadderTap = null;
            ladderTapTimer?.Stop();
            if (mode == EditorMode.Edit)
            {
                if (tap.Mark is Mark selected)
                {
                    ToggleEditMark(selected, tap.Region);
                }
                else
                {
                    ToggleEditRegion(tap.Region);
                }
            }
            else
            {
                ApplyTap(tap.Mark is Mark mark
                    ? new LadderTap(diagram.Ladder, tap.Region, mark)
                    : LadderTap.InEmptySpace(diagram.Ladder, tap.Region, tap.DocumentX));
            }
        }
    }

    private void ApplyTap(LadderTap edit)
    {
        if (!CanEdit || mode != EditorMode.Normal || markDrag is not null || markCreation is not null)
        {
            return;
        }

        edit.Apply();
        RecordLadderEdit(edit);
    }

    private void RecordLadderEdit(ILadderEdit edit)
    {
        undoEdits.Push(edit);
        redoEdits.Clear();
        RefreshLadderEdit();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        PrepareForDocumentCommand();
        if (CanEdit && undoEdits.TryPop(out var edit))
        {
            ClearConnectSelection();
            edit.Undo();
            redoEdits.Push(edit);
            RefreshLadderEdit();
        }
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        PrepareForDocumentCommand();
        if (CanEdit && redoEdits.TryPop(out var edit))
        {
            ClearConnectSelection();
            edit.Apply();
            undoEdits.Push(edit);
            RefreshLadderEdit();
        }
    }

    private void RefreshLadderEdit()
    {
        SyncCalibrationZoom();
        DrawLadder();
        UpdateDocumentTitle();
        UpdateEditCommands();
    }

    private void UpdateEditCommands()
    {
        bool canUndo = CanEdit && undoEdits.Count > 0;
        bool canRedo = CanEdit && redoEdits.Count > 0;
        UndoMenuItem.IsEnabled = UndoButton.IsEnabled = canUndo;
        RedoMenuItem.IsEnabled = RedoButton.IsEnabled = canRedo;
        UpdateCalibrationCommands();
        UpdateSelectionCommands();
    }
}
