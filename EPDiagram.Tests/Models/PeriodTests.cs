using System.Text.Json;
using System.Text.Json.Nodes;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class PeriodTests
{
    private const string PortablePeriodJson = """
        {
          "name": "Dynamic",
          "duration": 129.2616729736328,
          "color": {
            "light": { "space": "srgb", "red": 0.1, "green": 0.2, "blue": 0.3, "alpha": 0.75 },
            "dark": { "space": "srgb", "red": 0.8, "green": 0.6, "blue": 0.4, "alpha": 0.5 }
          },
          "resettable": true,
          "offset": 2
        }
        """;

    [TestMethod]
    public void NewPeriodsHaveSwiftDefaultsAndDistinctIdentities()
    {
        var first = new Period();
        var second = new Period();

        Assert.AreNotEqual(Guid.Empty, first.Id);
        Assert.AreNotEqual(first, second);
        Assert.IsTrue(first.IsSimilarTo(second));
        Assert.AreEqual("NEW PERIOD", first.Name);
        Assert.AreEqual(500.0, first.Duration);
        Assert.AreEqual(new SrgbColor(52 / 255.0, 199 / 255.0, 89 / 255.0, 1), first.Color.Light);
        Assert.AreEqual(new SrgbColor(48 / 255.0, 209 / 255.0, 88 / 255.0, 1), first.Color.Dark);
        Assert.IsFalse(first.Resettable);
        Assert.AreEqual(0L, first.Offset);
    }

    [TestMethod]
    public void SimilarityIncludesEveryPersistedField()
    {
        var period = new Period();

        Assert.IsFalse(period.IsSimilarTo(period with { Name = "Other" }));
        Assert.IsFalse(period.IsSimilarTo(period with { Duration = 200 }));
        Assert.IsFalse(period.IsSimilarTo(period with { Resettable = true }));
        Assert.IsFalse(period.IsSimilarTo(period with { Offset = 1 }));
        Assert.IsFalse(period.IsSimilarTo(period with { Color = period.Color with { Dark = period.Color.Light } }));
    }

    [TestMethod]
    public void ListSimilarityComparesCountAndOrder()
    {
        var first = new Period();
        var second = new Period { Name = "Other" };

        Assert.IsTrue(Period.PeriodsAreSimilar([], []));
        Assert.IsTrue(Period.PeriodsAreSimilar([first, second], [new Period(), new Period { Name = "Other" }]));
        Assert.IsFalse(Period.PeriodsAreSimilar([first, second], [first]));
        Assert.IsFalse(Period.PeriodsAreSimilar([first, second], [second, first]));
    }

    [TestMethod]
    public void PortableJsonPreservesBothAppearancesAndRegeneratesIdentity()
    {
        var period = JsonSerializer.Deserialize<Period>(PortablePeriodJson);

        Assert.AreEqual("Dynamic", period.Name);
        Assert.AreEqual(129.2616729736328, period.Duration);
        Assert.IsTrue(period.Resettable);
        Assert.AreEqual(2L, period.Offset);
        Assert.AreEqual(new SrgbColor(0.1, 0.2, 0.3, 0.75), period.Color.Light);
        Assert.AreEqual(new SrgbColor(0.8, 0.6, 0.4, 0.5), period.Color.Dark);

        string saved = JsonSerializer.Serialize(period);
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(PortablePeriodJson), JsonNode.Parse(saved)));
        var reopened = JsonSerializer.Deserialize<Period>(saved);
        Assert.AreNotEqual(Guid.Empty, reopened.Id);
        Assert.AreNotEqual(period.Id, reopened.Id);
        Assert.IsTrue(period.IsSimilarTo(reopened));
    }

    [TestMethod]
    public void FixedTranslucentColorRoundTripsWithIdenticalAppearances()
    {
        var color = new SrgbColor(0.4, 0.4, 0.4, 0.25);
        var period = new Period { Color = new DiagramRgbaColor(color) };

        var reopened = JsonSerializer.Deserialize<Period>(JsonSerializer.Serialize(period));

        Assert.AreEqual(color, reopened.Color.Light);
        Assert.AreEqual(color, reopened.Color.Dark);
    }

    [TestMethod]
    [DataRow("dark")]
    [DataRow("alpha")]
    [DataRow("space")]
    [DataRow("duration")]
    public void RejectsMissingRequiredFields(string field)
    {
        var json = JsonNode.Parse(PortablePeriodJson)!.AsObject();
        JsonObject target = field switch
        {
            "duration" => json,
            "dark" => json["color"]!.AsObject(),
            _ => json["color"]!["light"]!.AsObject()
        };
        target.Remove(field);

        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<Period>(json.ToJsonString()));
    }

    [TestMethod]
    [DataRow("space", "\"display-p3\"")]
    [DataRow("red", "2")]
    [DataRow("blue", "-0.1")]
    [DataRow("alpha", "1e400")]
    [DataRow("green", "\"0.5\"")]
    public void RejectsInvalidColorComponents(string field, string value)
    {
        var json = JsonNode.Parse(PortablePeriodJson)!;
        json["color"]!["dark"]![field] = JsonNode.Parse(value);

        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<Period>(json.ToJsonString()));
    }

    [TestMethod]
    public void RejectsLegacyArchiveColors()
    {
        var json = JsonNode.Parse(PortablePeriodJson)!;
        json["color"] = "AA==";

        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<Period>(json.ToJsonString()));
    }

    [TestMethod]
    public void RejectsWritingInvalidColor()
    {
        var period = new Period { Color = new DiagramRgbaColor(new SrgbColor(double.NaN, 0, 0, 1)) };

        Assert.ThrowsException<JsonException>(() => JsonSerializer.Serialize(period));
    }
}
