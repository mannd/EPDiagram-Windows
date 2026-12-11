using System.Text.Json;
using System.Text.Json.Nodes;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class LadderTemplateTests
{
    private const string SwiftTemplateJson = """
        {
          "id":"60a801d5-f8e6-4cf5-b8f9-2ca05bb15595",
          "name":"A-AV-V Ladder",
          "description":"Basic ladder with commonly used regions",
          "leftMargin":50,
          "regionTemplates":[
            {"id":"a4ce7c25-b367-45a1-a7d0-50b6bf304bd0","unitHeight":1,"description":"Atrium","style":3,"name":"A"},
            {"id":"3924856a-b999-40e3-94ca-e2412e78640b","unitHeight":2,"description":"Atrioventricular","style":3,"name":"AV"},
            {"id":"9c79328e-6a04-44ea-9cff-04fd112e2c0f","unitHeight":1,"description":"Ventricular","style":3,"name":"V"}
          ]
        }
        """;

    [TestMethod]
    public void EmptyTemplateHasSwiftDefaults()
    {
        var template = new LadderTemplate();

        Assert.AreNotEqual(Guid.Empty, template.Id);
        Assert.AreEqual("", template.Name);
        Assert.AreEqual("", template.Description);
        Assert.AreEqual(50.0, template.LeftMargin);
        Assert.AreEqual(0, template.RegionTemplates.Count);
    }

    [TestMethod]
    [DataRow(0, "A-AV-V", "A,AV,V", "1,2,1")]
    [DataRow(1, "SA-A-AVN-V", "SA,A,AVN,V", "1,2,2,1")]
    [DataRow(2, "A-AVN-H-V", "A,AVN,H,V", "2,4,1,2")]
    [DataRow(3, "A-V", "A,V", "1,1")]
    public void BuiltInTemplatesPreserveOrderAndHeights(int index, string name, string regions, string heights)
    {
        var templates = LadderTemplate.DefaultTemplates();
        var template = templates[index];

        Assert.AreEqual(4, templates.Count);
        Assert.AreEqual(LadderTemplate.DefaultTemplate().Name, templates[0].Name);
        Assert.AreEqual(name + " Ladder", template.Name);
        Assert.AreEqual(regions, string.Join(",", template.RegionTemplates.Select(region => region.Name)));
        Assert.AreEqual(heights, string.Join(",", template.RegionTemplates.Select(region => region.UnitHeight)));
        Assert.IsTrue(template.RegionTemplates.All(region => region.Style == Mark.MarkStyle.Inherited));
    }

    [TestMethod]
    public void EqualityUsesIdentityAndOrderedContents()
    {
        var template = LadderTemplate.CreateAV();
        var regions = template.RegionTemplates.ToList();
        var copy = template with { RegionTemplates = regions };

        Assert.AreEqual(template, copy);
        Assert.AreEqual(template.GetHashCode(), copy.GetHashCode());
        Assert.AreNotEqual(template, LadderTemplate.CreateAV());

        regions.Reverse();
        Assert.AreEqual(template, copy);
        Assert.AreNotEqual(template, copy with { RegionTemplates = regions });
    }

    [TestMethod]
    public void SwiftJsonRoundTrips()
    {
        var template = JsonSerializer.Deserialize<LadderTemplate>(SwiftTemplateJson)!;
        var saved = JsonSerializer.SerializeToNode(template);

        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(SwiftTemplateJson), saved));
        Assert.AreEqual(template, saved.Deserialize<LadderTemplate>());
    }

    [TestMethod]
    [DataRow("null")]
    [DataRow("[null]")]
    [DataRow("[{}]")]
    public void RejectsInvalidRegionTemplates(string value)
    {
        var json = JsonNode.Parse(SwiftTemplateJson)!;
        json["regionTemplates"] = JsonNode.Parse(value);

        Assert.ThrowsException<JsonException>(() => json.Deserialize<LadderTemplate>());
    }
}
