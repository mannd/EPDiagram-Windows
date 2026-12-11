using System.Text.Json;
using System.Text.Json.Nodes;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class RegionTests
{
    [TestMethod]
    public void RegionAndTemplateCopyMetadataAndGenerateNewIds()
    {
        var template = new RegionTemplate
        {
            Name = "AV",
            Description = "Atrioventricular",
            UnitHeight = 2,
            Style = Mark.MarkStyle.Dotted
        };
        var region = new Region(template);
        RegionTemplate copied = region.ToTemplate();

        Assert.AreNotEqual(template.Id, region.Id);
        Assert.AreNotEqual(template.Id, copied.Id);
        Assert.AreEqual(template, copied with { Id = template.Id });
        Assert.AreEqual(Region.RegionMode.Normal, region.Mode);
        Assert.AreEqual(0, region.Marks.Count);
        Assert.AreEqual(1L, new RegionTemplate().UnitHeight);
    }

    [TestMethod]
    public void RelativeYIncludesBothBoundaries()
    {
        var region = new Region(new RegionTemplate())
        {
            ProximalBoundaryY = 200,
            DistalBoundaryY = 500
        };

        Assert.AreEqual(300.0, region.Height);
        Assert.AreEqual(0.0, region.RelativeYPosition(200));
        Assert.AreEqual(1.0 / 3, region.RelativeYPosition(300));
        Assert.AreEqual(1.0, region.RelativeYPosition(500));
        Assert.IsNull(region.RelativeYPosition(199));
        Assert.IsNull(region.RelativeYPosition(501));
    }

    [TestMethod]
    public void RegionEqualityUsesIdAndAppendPreservesOrder()
    {
        var region = new Region(new RegionTemplate());
        var sameRegion = new Region(new RegionTemplate()) { Id = region.Id, Name = "Edited" };
        var first = new Mark(1);
        var second = new Mark(2);
        region.AppendMark(first);
        region.AppendMark(second);

        Assert.IsTrue(region == sameRegion);
        Assert.AreEqual(region.GetHashCode(), sameRegion.GetHashCode());
        CollectionAssert.AreEqual(new[] { first, second }, region.Marks);
    }

    [TestMethod]
    public void SwiftTemplateJsonRoundTrips()
    {
        const string json = """
            {"id":"3924856a-b999-40e3-94ca-e2412e78640b","unitHeight":2,
             "description":"Atrioventricular","style":3,"name":"AV"}
            """;
        var template = JsonSerializer.Deserialize<RegionTemplate>(json);

        Assert.AreEqual(Mark.MarkStyle.Inherited, template.Style);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(json), JsonSerializer.SerializeToNode(template)));
    }

    [TestMethod]
    public void SwiftRegionJsonPreservesBothStyleFieldsAndNestedPeriods()
    {
        const string json = """
            {"id":"7816dab7-2b00-4a31-b474-54c2db4a126f","name":"A",
             "longDescription":"Atrium","unitHeight":1,"proximalBoundaryY":89.83333333333333,
             "distalBoundaryY":269.5,"mode":3,"_style":3,"style":2,"marks":[]}
            """;
        var expected = JsonNode.Parse(json)!.AsObject();
        var mark = new Mark(42) { Periods = [new Period()] };
        expected["marks"]!.AsArray().Add(JsonSerializer.SerializeToNode(mark));

        var region = expected.Deserialize<Region>()!;

        Assert.AreEqual(Mark.MarkStyle.Dotted, region.Style);
        Assert.AreEqual(mark.Id, region.Marks.Single().Id);
        Assert.IsTrue(mark.Periods.Single().IsSimilarTo(region.Marks.Single().Periods.Single()));
        Assert.IsTrue(JsonNode.DeepEquals(expected, JsonSerializer.SerializeToNode(region)));
    }
}
