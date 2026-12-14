using EPDiagram.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace EPDiagram;

public sealed partial class MainPage
{
    private enum EditorMode { Normal, Edit, Connect, Calibrate }

    private readonly EditorMode mode = EditorMode.Normal;
    private readonly Stack<LadderTap> undoEdits = new();
    private readonly Stack<LadderTap> redoEdits = new();
    private LadderTap? savedEdit;

    private LadderTap? CurrentEdit => undoEdits.TryPeek(out var edit) ? edit : null;

    private bool CanEdit => !IsFileOperationInProgress && !owner.IsClosing
        && !owner.OwnerApp.IsGlobalFileOperationInProgress;

    private void TapLadderLabel(Region region) => ApplyTap(new LadderTap(diagram.Ladder, region));

    private void LadderViewport_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (!CanEdit || mode != EditorMode.Normal)
        {
            return;
        }

        var position = e.GetPosition(LadderViewport);
        if (ladderDrawing.HitMark(position) is { } hit)
        {
            ApplyTap(new LadderTap(diagram.Ladder, hit.Region, hit.Mark));
            e.Handled = true;
        }
        else if (ladderDrawing.HitRegion(position) is Region region)
        {
            ApplyTap(LadderTap.InEmptySpace(diagram.Ladder, region, horizontalViewport.ToDocumentX(position.X)));
            e.Handled = true;
        }
    }

    private void ApplyTap(LadderTap edit)
    {
        if (!CanEdit || mode != EditorMode.Normal)
        {
            return;
        }

        edit.Apply();
        undoEdits.Push(edit);
        redoEdits.Clear();
        RefreshLadderEdit();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit && undoEdits.TryPop(out var edit))
        {
            edit.Undo();
            redoEdits.Push(edit);
            RefreshLadderEdit();
        }
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit && redoEdits.TryPop(out var edit))
        {
            edit.Apply();
            undoEdits.Push(edit);
            RefreshLadderEdit();
        }
    }

    private void RefreshLadderEdit()
    {
        DrawLadder();
        UpdateDocumentTitle();
        UpdateEditCommands();
    }

    private void UpdateEditCommands()
    {
        UndoMenuItem.IsEnabled = CanEdit && undoEdits.Count > 0;
        RedoMenuItem.IsEnabled = CanEdit && redoEdits.Count > 0;
    }
}
