using System.Text.Json;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LinkedMarkIdsTests
{
    [TestMethod]
    public void CountsDistinctIdsAndRemovesAllOccurrences()
    {
        Guid shared = Guid.NewGuid();
        Guid unique = Guid.NewGuid();
        var links = new LinkedMarkIds { Proximal = [shared], Middle = [unique], Distal = [shared] };

        Assert.AreEqual(2, links.Count);
        links.Remove(shared);
        Assert.AreEqual(0, links.Proximal.Count);
        Assert.AreEqual(0, links.Distal.Count);
        Assert.IsTrue(links.AllMarkIds.SetEquals([unique]));
        links.RemoveAll();
        Assert.AreEqual(0, links.Count);
    }

    [TestMethod]
    [DataRow("""{"proximal":[],"middle":[]}""")]
    [DataRow("""{"proximal":[],"middle":[],"distal":null}""")]
    public void RejectsMissingOrNullGroups(string json)
    {
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<LinkedMarkIds>(json));
    }

    [TestMethod]
    public void ResolvedMarksCanChangeModeAndBeRemoved()
    {
        var first = new Mark();
        var second = new Mark();
        var links = new LinkedMarks { Proximal = { first }, Middle = { second }, Distal = { first } };

        Assert.AreEqual(2, links.Count);
        links.SetMode(Mark.MarkMode.Linked);
        Assert.AreEqual(Mark.MarkMode.Linked, first.Mode);
        Assert.AreEqual(Mark.MarkMode.Linked, second.Mode);
        links.Remove(first);
        Assert.IsTrue(links.AllMarks.SetEquals([second]));
    }
}
