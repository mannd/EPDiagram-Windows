namespace EPDiagram.Core.Models;

public sealed class LadderSelectionDelete : ILadderEdit
{
    private readonly List<LadderTap> deletions = [];

    public LadderSelectionDelete(Ladder ladder, IEnumerable<Mark> selected)
    {
        foreach (Mark mark in selected.ToArray())
        {
            var deletion = LadderTap.DoubleTap(ladder, ladder.RegionOf(mark), mark, documentX: 0);
            deletion.Apply();
            deletions.Add(deletion);
        }
    }

    public void Apply()
    {
        foreach (LadderTap deletion in deletions)
        {
            deletion.Apply();
        }
    }

    public void Undo()
    {
        for (int i = deletions.Count - 1; i >= 0; i--)
        {
            deletions[i].Undo();
        }
    }
}
