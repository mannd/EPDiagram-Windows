using System.Text.Json;
using System.Text.Json.Serialization;
using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>A ladder mark with a segment in region coordinates.</summary>
public sealed class Mark : IEquatable<Mark>, IJsonOnDeserialized
{
    public Mark()
    {
    }

    public Mark(Segment segment) => Segment = segment;

    public Mark(double positionX) : this(new Segment(new(positionX, 0), new(positionX, 1)))
    {
    }

    [JsonPropertyName("id"), JsonRequired]
    public Guid Id { get; init; } = Guid.NewGuid();

    [JsonPropertyName("segment"), JsonRequired]
    public Segment Segment { get; set; }

    [JsonPropertyName("mode"), JsonRequired]
    public MarkMode Mode { get; set; } = MarkMode.Normal;

    [JsonPropertyName("anchor"), JsonRequired]
    public Anchor Anchor { get; set; } = Anchor.Middle;

    [JsonPropertyName("style"), JsonRequired]
    public MarkStyle Style { get; set; } = MarkStyle.Solid;

    [JsonPropertyName("emphasis"), JsonRequired]
    public MarkEmphasis Emphasis { get; set; } = MarkEmphasis.Normal;

    [JsonPropertyName("blockSite"), JsonRequired]
    public Endpoint BlockSite { get; set; } = Endpoint.None;

    [JsonPropertyName("blockSetting"), JsonRequired]
    public Endpoint BlockSetting { get; set; } = Endpoint.Auto;

    [JsonPropertyName("impulseOriginSite"), JsonRequired]
    public Endpoint ImpulseOriginSite { get; set; } = Endpoint.None;

    [JsonPropertyName("impulseOriginSetting"), JsonRequired]
    public Endpoint ImpulseOriginSetting { get; set; } = Endpoint.Auto;

    [JsonPropertyName("linkedMarkIDs"), JsonRequired]
    public LinkedMarkIds LinkedMarkIds { get; set; } = new();

    [JsonPropertyName("regionIndex"), JsonRequired]
    public long RegionIndex { get; set; } = -1;

    [JsonPropertyName("leftLabel"), JsonConverter(typeof(OptionalLabelConverter))]
    public string? LeftLabel { get; set; }

    [JsonPropertyName("proximalLabel"), JsonConverter(typeof(OptionalLabelConverter))]
    public string? ProximalLabel { get; set; }

    [JsonPropertyName("distalLabel"), JsonConverter(typeof(OptionalLabelConverter))]
    public string? DistalLabel { get; set; }

    [JsonPropertyName("periods")]
    public List<Period> Periods { get; set; } = [];

    [JsonIgnore]
    public double Height => Math.Abs(Segment.Distal.Y - Segment.Proximal.Y);

    [JsonIgnore]
    public double Width => Math.Abs(Segment.Distal.X - Segment.Proximal.X);

    [JsonIgnore]
    public double Length => Segment.Length;

    [JsonIgnore]
    public DiagramPoint EarliestPoint => Segment.EarliestPoint;

    [JsonIgnore]
    public DiagramPoint LatestPoint => Segment.LatestPoint;

    [JsonIgnore]
    public Endpoint EarlyEndpoint => GetEndpoint(Endpoint.Proximal, Endpoint.Distal);

    [JsonIgnore]
    public Endpoint LateEndpoint => GetEndpoint(Endpoint.Distal, Endpoint.Proximal);

    [JsonIgnore]
    public DiagramPoint Midpoint => Segment.Normalized().Midpoint;

    [JsonIgnore]
    public double MidpointX => Segment.Midpoint.X;

    private Endpoint GetEndpoint(Endpoint forward, Endpoint reversed)
    {
        if (Segment.Proximal.X < Segment.Distal.X)
        {
            return forward;
        }

        return Segment.Proximal.X > Segment.Distal.X ? reversed : Endpoint.None;
    }

    public void SwapEnds() => Segment = new Segment(Segment.Distal, Segment.Proximal);

    public void SwapAnchors() => Anchor = Anchor switch
    {
        Anchor.Proximal => Anchor.Distal,
        Anchor.Distal => Anchor.Proximal,
        _ => Anchor
    };

    public DiagramPoint GetAnchorPosition()
    {
        Segment normalized = Segment.Normalized();
        return Anchor switch
        {
            Anchor.Proximal => normalized.Proximal,
            Anchor.Distal => normalized.Distal,
            Anchor.Middle => normalized.Midpoint,
            _ => throw new ArgumentOutOfRangeException(nameof(Anchor))
        };
    }

    /// <summary>Perpendicular distance to the line through the segment's endpoints.</summary>
    public double DistanceTo(DiagramPoint point)
    {
        DiagramPoint start = Segment.Proximal;
        DiagramPoint end = Segment.Distal;
        double crossProduct = (end.Y - start.Y) * (point.X - start.X)
            - (end.X - start.X) * (point.Y - start.Y);
        return Math.Abs(crossProduct) / Length;
    }

    public void Move(Movement movement, DiagramPoint position) =>
        Segment = SegmentAfterMovement(movement, position);

    public Segment SegmentAfterMovement(Movement movement, DiagramPoint position)
    {
        bool horizontal = movement switch
        {
            Movement.Horizontal => true,
            Movement.Omnidirectional => false,
            _ => throw new ArgumentOutOfRangeException(nameof(movement))
        };

        DiagramPoint start = Segment.Proximal;
        DiagramPoint end = Segment.Distal;
        switch (Anchor)
        {
            case Anchor.Proximal:
                return Segment with { Proximal = horizontal ? start with { X = position.X } : position };
            case Anchor.Distal:
                return Segment with { Distal = horizontal ? end with { X = position.X } : position };
            case Anchor.Middle:
                double halfWidth = (start.X - end.X) / 2;
                double halfHeight = (start.Y - end.Y) / 2;
                return new Segment(
                    new(position.X + halfWidth, horizontal ? start.Y : position.Y + halfHeight),
                    new(position.X - halfWidth, horizontal ? end.Y : position.Y - halfHeight));
            default:
                throw new ArgumentOutOfRangeException(nameof(Anchor));
        }
    }

    public void ApplyAngle(double degrees)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(degrees, 90);
        double deltaX = Math.Tan(double.DegreesToRadians(degrees)) * Height;
        Segment = Segment with { Distal = Segment.Distal with { X = Segment.Distal.X + deltaX } };
    }

    /// <summary>Tests whether both endpoints precede the corresponding endpoints of another mark.</summary>
    public bool IsEarlierThan(Mark other) =>
        Segment.Proximal.X < other.Segment.Proximal.X && Segment.Distal.X < other.Segment.Distal.X;

    public bool Equals(Mark? other) => other is not null && Id == other.Id;
    public override bool Equals(object? obj) => obj is Mark other && Equals(other);
    public override int GetHashCode() => Id.GetHashCode();
    public static bool operator ==(Mark? left, Mark? right) => Equals(left, right);
    public static bool operator !=(Mark? left, Mark? right) => !Equals(left, right);

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Periods is null || LinkedMarkIds is null)
        {
            throw new JsonException("A mark requires a linked ID object and a non-null period array when present.");
        }

        if (!Enum.IsDefined(Mode) || !Enum.IsDefined(Anchor)
            || !Enum.IsDefined(Style) || !Enum.IsDefined(Emphasis))
        {
            throw new JsonException("The mark has an unknown mode, anchor, style, or emphasis.");
        }
    }

    public enum MarkStyle { Solid = 0, Dashed = 1, Dotted = 2, Inherited = 3 }
    public enum MarkEmphasis { Normal = 0, Bold = 1 }
    public enum MarkMode { Attached = 0, Linked = 1, Selected = 2, Connected = 3, Normal = 4 }
    public enum LabelPosition { Left = 0, Proximal = 1, Distal = 2 }

    [JsonConverter(typeof(EndpointConverter))]
    public enum Endpoint { Proximal, Distal, Random, None, Auto }

    private sealed class EndpointConverter : JsonConverter<Endpoint>
    {
        public override Endpoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String ? reader.GetString() switch
            {
                "proximal" => Endpoint.Proximal,
                "distal" => Endpoint.Distal,
                "random" => Endpoint.Random,
                "none" => Endpoint.None,
                "auto" => Endpoint.Auto,
                _ => throw new JsonException("Unknown mark endpoint.")
            } : throw new JsonException("A mark endpoint must be a string.");

        public override void Write(Utf8JsonWriter writer, Endpoint value, JsonSerializerOptions options)
        {
            if (!Enum.IsDefined(value))
            {
                throw new JsonException("Unknown mark endpoint.");
            }

            writer.WriteStringValue(value.ToString().ToLowerInvariant());
        }
    }

    private sealed class OptionalLabelConverter : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                return reader.GetString();
            }

            reader.Skip();
            return null;
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value);
    }
}
