using System.Text.Json;
using System.Text.Json.Nodes;
using EPDiagram.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace EPDiagram.Tests.Models;

[TestClass]
public sealed class ImageWrapperTests
{
    [TestMethod]
    public void AbsentImageUsesSwiftNullFlag()
    {
        const string json = """{"null":true}""";
        var wrapper = JsonSerializer.Deserialize<ImageWrapper>(json);

        Assert.IsFalse(wrapper.HasImage);
        Assert.IsTrue(wrapper.EncodedBytes.IsEmpty);
        Assert.AreEqual(json, JsonSerializer.Serialize(wrapper));
    }

    [TestMethod]
    public void PresentImageRoundTripsWithoutChangingBytes()
    {
        const string json = """{"image":"/9j/4AAQSkZJRgAB","null":false}""";
        var expected = Convert.FromBase64String("/9j/4AAQSkZJRgAB");
        var wrapper = JsonSerializer.Deserialize<ImageWrapper>(json);

        Assert.IsTrue(wrapper.HasImage);
        CollectionAssert.AreEqual(expected, wrapper.EncodedBytes.ToArray());
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(json), JsonSerializer.SerializeToNode(wrapper)));
    }

    [TestMethod]
    public void CopiesSuppliedBytes()
    {
        byte[] bytes = [1, 2, 3];
        var wrapper = new ImageWrapper(bytes);
        bytes[0] = 4;

        Assert.AreEqual((byte)1, wrapper.EncodedBytes.Span[0]);
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("""{"null":"false","image":"AQ=="}""")]
    [DataRow("""{"null":false}""")]
    [DataRow("""{"null":false,"image":null}""")]
    [DataRow("""{"null":false,"image":""}""")]
    [DataRow("""{"null":false,"image":"?"}""")]
    public void RejectsMalformedImageWrappers(string json)
    {
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<ImageWrapper>(json));
    }
}
