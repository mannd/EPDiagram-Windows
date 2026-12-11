using System.Text.Json;
using System.Text.Json.Serialization;

namespace EPDiagram.Core.Models;

/// <summary>Optional encoded image data from a diagram document.</summary>
[JsonConverter(typeof(ImageWrapperJsonConverter))]
public readonly struct ImageWrapper
{
    private readonly byte[]? encodedBytes;

    public ImageWrapper(ReadOnlySpan<byte> encodedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfZero(encodedBytes.Length);
        this.encodedBytes = encodedBytes.ToArray();
    }

    public ReadOnlyMemory<byte> EncodedBytes => encodedBytes;

    public bool HasImage => encodedBytes is not null;
}

internal sealed class ImageWrapperJsonConverter : JsonConverter<ImageWrapper>
{
    public override ImageWrapper Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("null", out JsonElement nullFlag)
            || nullFlag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new JsonException("A diagram image wrapper requires a Boolean null flag.");
        }

        if (nullFlag.GetBoolean())
        {
            return default;
        }

        if (!root.TryGetProperty("image", out JsonElement image) || image.ValueKind != JsonValueKind.String
            || !image.TryGetBytesFromBase64(out byte[]? bytes) || bytes.Length == 0)
        {
            throw new JsonException("A non-null diagram image requires nonempty base64 data.");
        }

        return new ImageWrapper(bytes);
    }

    public override void Write(Utf8JsonWriter writer, ImageWrapper value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteBoolean("null", !value.HasImage);
        if (value.HasImage)
        {
            writer.WriteBase64String("image", value.EncodedBytes.Span);
        }

        writer.WriteEndObject();
    }
}
