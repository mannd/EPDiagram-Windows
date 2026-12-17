using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace EPDiagram;

public sealed partial class MainPage
{
    private readonly HashSet<Mark> connectHighlights = [];
    private (Mark Mark, DiagramPoint Position)? connectStart;

    private void EnterConnect_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit)
        {
            PrepareForDocumentCommand();
            SetEditorMode(EditorMode.Connect);
            DrawLadder();
        }
    }

    private void ClearConnectSelection()
    {
        connectStart = null;
        connectHighlights.Clear();
    }

    private void TapToConnect(Point position)
    {
        if (ladderDrawing.HitRow(position) is not { } row)
        {
            return;
        }

        var hit = ladderDrawing.HitMark(position);
        Mark? mark = ReferenceEquals(hit?.Region, row.Region) ? hit?.Mark : null;
        var tap = new DiagramPoint(horizontalViewport.ToDocumentX(position.X),
            (position.Y - row.Top) / row.Height);
        if (connectStart is not { } start)
        {
            if (mark is not null)
            {
                ClearConnectSelection();
                connectStart = (mark, tap);
                connectHighlights.Add(mark);
                DrawLadder();
            }

            return;
        }

        if (mark == start.Mark)
        {
            return;
        }

        Ladder ladder = diagram.Ladder;
        LadderConnection? connection = mark is null
            ? LadderConnection.ToEmptySpace(ladder, start.Mark, row.Region, tap)
            : LadderConnection.Between(ladder, start.Mark, start.Position, mark, tap,
                horizontalViewport.Zoom, start.Mark.RegionIndex < mark.RegionIndex
                    ? row.Height : ladderDrawing.GetRowHeight(ladder.RegionOf(start.Mark)));
        if (connection is null && mark is null)
        {
            return;
        }

        ClearConnectSelection();
        if (connection is null)
        {
            DrawLadder();
            return;
        }

        connectHighlights.Add(start.Mark);
        if (mark is not null)
        {
            connectHighlights.Add(mark);
        }

        connectHighlights.Add(connection.Connector);
        connection.Apply();
        RecordLadderEdit(connection);
    }
}
