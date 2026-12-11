using System.Text.Json;

namespace EPDiagram.Core.Models;

/// <summary>Reads and writes complete UTF-8 version 5 diagram documents.</summary>
public static class DiagramJsonCodec
{
    public static Diagram Read(ReadOnlyMemory<byte> json)
    {
        using var document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("fileVersion", out JsonElement versionElement)
            || versionElement.ValueKind != JsonValueKind.Number
            || !versionElement.TryGetInt64(out long version))
        {
            throw new JsonException("A diagram requires an integer fileVersion.");
        }

        RequireSupportedVersion(version);
        return root.Deserialize<Diagram>() ?? throw new JsonException("A diagram object is required.");
    }

    public static byte[] Write(Diagram diagram)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        RequireSupportedVersion(diagram.FileVersion);
        return JsonSerializer.SerializeToUtf8Bytes(diagram);
    }

    private static void RequireSupportedVersion(long version)
    {
        if (version != Diagram.CurrentFileVersion)
        {
            throw new UnsupportedDiagramVersionException(version);
        }
    }
}

public sealed class UnsupportedDiagramVersionException(long fileVersion)
    : JsonException($"EP Diagram for Windows requires diagram file version {Diagram.CurrentFileVersion}. This file uses version {fileVersion}.")
{
    public long FileVersion { get; } = fileVersion;
}
