namespace EPDiagram.Core.Models;

/// <summary>Resolved linked marks, grouped by their relation to the source mark's region.</summary>
public sealed class LinkedMarks
{
    public HashSet<Mark> Proximal { get; } = [];
    public HashSet<Mark> Middle { get; } = [];
    public HashSet<Mark> Distal { get; } = [];

    public HashSet<Mark> AllMarks => [.. Proximal, .. Middle, .. Distal];
    public int Count => AllMarks.Count;

    public void Remove(Mark mark)
    {
        Proximal.Remove(mark);
        Middle.Remove(mark);
        Distal.Remove(mark);
    }

    public void SetMode(Mark.MarkMode mode)
    {
        foreach (Mark mark in AllMarks)
        {
            mark.Mode = mode;
        }
    }
}
