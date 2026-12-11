using System.Text.Json;
using System.Text.Json.Serialization;
using EPDiagram.Core.Geometry;

namespace EPDiagram.Core.Models;

/// <summary>The ordered regions, marks, and editing state of a ladder diagram.</summary>
public sealed partial class Ladder : IJsonOnDeserialized, IJsonOnSerializing
{
    public const int MinRegionCount = 1;
    public const int MaxRegionCount = 5;

    private Dictionary<Guid, Mark> registry = [];
    private Region? activeRegion;
    private Mark? attachedMark;
    private Guid? activeRegionId;
    private Guid? attachedMarkId;
    private List<Guid>? connectedMarkIds = [];

    [JsonConstructor]
    private Ladder()
    {
    }

    public Ladder(LadderTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        Template = template;
        Name = template.Name;
        LongDescription = template.Description;
        LeftMargin = template.LeftMargin;
        RegionRecords.AddRange(template.RegionTemplates.Select(region => new Region(region)));
    }

    [JsonPropertyName("id"), JsonRequired]
    public Guid Id { get; init; } = Guid.NewGuid();

    [JsonInclude, JsonPropertyName("template"), JsonRequired]
    public LadderTemplate Template { get; private init; } = new();

    [JsonPropertyName("name"), JsonRequired]
    public string Name { get; set; } = "";

    [JsonPropertyName("longDescription"), JsonRequired]
    public string LongDescription { get; set; } = "";

    [JsonPropertyName("leftMargin"), JsonRequired]
    public double LeftMargin { get; set; } = 50;

    [JsonInclude, JsonPropertyName("regions"), JsonRequired]
    private List<Region> RegionRecords { get; init; } = [];

    [JsonPropertyName("defaultMarkStyle"), JsonRequired]
    public Mark.MarkStyle DefaultMarkStyle { get; set; } = Mark.MarkStyle.Solid;

    [JsonInclude, JsonPropertyName("activeRegionID"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private Guid? ActiveRegionId
    {
        get => activeRegion?.Id;
        set => activeRegionId = value;
    }

    [JsonInclude, JsonPropertyName("attachedMarkID"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    private Guid? AttachedMarkId
    {
        get => attachedMark?.Id;
        set => attachedMarkId = value;
    }

    [JsonInclude, JsonPropertyName("connectedMarkIDs")]
    private List<Guid>? ConnectedMarkIds
    {
        get => ConnectedMarks.Select(mark => mark.Id).ToList();
        set => connectedMarkIds = value;
    }

    [JsonIgnore]
    public IReadOnlyList<Region> Regions => RegionRecords.AsReadOnly();

    [JsonIgnore]
    public int RegionCount => RegionRecords.Count;

    [JsonIgnore]
    public Region? FirstRegion => RegionRecords.FirstOrDefault();

    [JsonIgnore]
    public Region? LastRegion => RegionRecords.LastOrDefault();

    [JsonIgnore]
    public Region? ActiveRegion
    {
        get => activeRegion;
        set
        {
            if (value is not null)
            {
                RequireRegion(value);
            }

            activeRegion = value;
            NormalizeRegions();
            if (value is not null)
            {
                value.Mode = Region.RegionMode.Active;
            }
        }
    }

    [JsonIgnore]
    public Mark? AttachedMark
    {
        get => attachedMark;
        set
        {
            if (value is not null && !ReferenceEquals(Lookup(value.Id), value))
            {
                throw new ArgumentException("The attached mark must belong to this ladder.", nameof(value));
            }

            attachedMark = value;
            NormalizeAllMarks();
            if (value is not null)
            {
                SetModeForMarkIds(Mark.MarkMode.Linked, value.LinkedMarkIds);
                value.Mode = Mark.MarkMode.Attached;
            }
        }
    }

    [JsonIgnore]
    public List<Mark> ConnectedMarks { get; } = [];

    [JsonIgnore]
    public Zone Zone { get; } = new();

    public static Ladder DefaultLadder() => new(LadderTemplate.DefaultTemplate());

    public Ladder FreshLadder() => new(Template);

    public Mark? Lookup(Guid id) => registry.GetValueOrDefault(id);

    public HashSet<Mark> Lookup(IEnumerable<Guid> ids) => [.. ids.Select(Lookup).OfType<Mark>()];

    public void ReregisterAllMarks() => registry = BuildCanonicalMaps().Marks;

    public IEnumerable<Mark> AllMarks() => RegionRecords.SelectMany(region => region.Marks);

    public bool HasMarks() => RegionRecords.Exists(region => region.Marks.Count > 0);

    public Mark AddMark(double positionX, Region region) => AddMark(new Mark(positionX), region);

    public Mark AddMark(Segment segment, Region region) => AddMark(new Mark(segment), region);

    public Mark AddMark(Mark mark, Region region, bool newMark = true)
    {
        int index = RequireRegion(region);
        EnsureMarkCanBeAdded(mark);
        if (newMark)
        {
            mark.Style = region.Style == Mark.MarkStyle.Inherited ? DefaultMarkStyle : region.Style;
        }

        mark.RegionIndex = index;
        region.AppendMark(mark);
        registry.Add(mark.Id, mark);
        return mark;
    }

    public void DeleteMark(Mark mark)
    {
        Region? region = RegionRecords.Find(candidate => candidate.Marks.Exists(item => ReferenceEquals(item, mark)));
        if (region is null)
        {
            return;
        }

        RemoveMarkIdReferences(mark.Id);
        NormalizeAllMarks();
        RemoveCanonicalMark(region, mark);
    }

    public void DeleteMarksInRegion(Region region)
    {
        RequireRegion(region);
        NormalizeAllMarks();
        foreach (Mark mark in region.Marks.ToArray())
        {
            RemoveMarkIdReferences(mark.Id);
            RemoveCanonicalMark(region, mark);
        }
    }

    public void RemoveMarkIdReferences(Guid id)
    {
        foreach (Mark mark in AllMarks())
        {
            mark.LinkedMarkIds.Remove(id);
        }
    }

    private void RemoveCanonicalMark(Region region, Mark mark)
    {
        region.Marks.Remove(mark);
        ForgetMark(mark);
    }

    private void ForgetMark(Mark mark)
    {
        registry.Remove(mark.Id);
        ConnectedMarks.RemoveAll(candidate => candidate == mark);
        if (attachedMark == mark)
        {
            attachedMark = null;
        }
    }

    public void AddRegion(Region region)
    {
        ArgumentNullException.ThrowIfNull(region);
        if (IndexOfRegion(region) is not null)
        {
            throw new ArgumentException("A region with the same ID already belongs to the ladder.", nameof(region));
        }

        var ids = new HashSet<Guid>();
        foreach (Mark mark in region.Marks)
        {
            EnsureMarkCanBeAdded(mark);
            if (!ids.Add(mark.Id))
            {
                throw new ArgumentException("The region contains duplicate mark IDs.", nameof(region));
            }
        }

        foreach (Mark mark in region.Marks)
        {
            mark.RegionIndex = RegionCount;
            registry.Add(mark.Id, mark);
        }

        RegionRecords.Add(region);
    }

    public void RemoveRegion(Region region)
    {
        RequireRegion(region);
        RegionRecords.Remove(region);
        foreach (Mark mark in region.Marks)
        {
            RemoveMarkIdReferences(mark.Id);
            ForgetMark(mark);
        }

        if (activeRegion == region)
        {
            activeRegion = null;
        }

        Zone.Regions.Remove(region);
        if (Zone.StartingRegion == region)
        {
            Zone.StartingRegion = null;
        }

        ReindexMarks();
    }

    public void ReindexMarks()
    {
        for (int index = 0; index < RegionCount; index++)
        {
            foreach (Mark mark in RegionRecords[index].Marks)
            {
                mark.RegionIndex = index;
            }
        }
    }

    public int? IndexOfRegion(Region? region)
    {
        int index = RegionRecords.FindIndex(candidate => candidate == region);
        return index >= 0 ? index : null;
    }

    public Region RegionAt(int index) => RegionRecords[index];

    public Region RegionOf(Mark mark) => RegionAt(checked((int)mark.RegionIndex));

    public Region? RegionBefore(Region region) =>
        IndexOfRegion(region) is int index && index > 0 ? RegionAt(index - 1) : null;

    public Region? RegionAfter(Region region) =>
        IndexOfRegion(region) is int index && index < RegionCount - 1 ? RegionAt(index + 1) : null;

    private int RequireRegion(Region region) =>
        IndexOfRegion(region) is int index && ReferenceEquals(RegionAt(index), region)
            ? index
            : throw new ArgumentException("The region must belong to this ladder.", nameof(region));

    private void EnsureMarkCanBeAdded(Mark mark)
    {
        ArgumentNullException.ThrowIfNull(mark);
        if (registry.ContainsKey(mark.Id) || AllMarks().Any(candidate => candidate == mark))
        {
            throw new ArgumentException("A mark with the same ID already belongs to the ladder.", nameof(mark));
        }
    }

    private (Dictionary<Guid, Region> Regions, Dictionary<Guid, Mark> Marks) BuildCanonicalMaps()
    {
        var regions = new Dictionary<Guid, Region>();
        var marks = new Dictionary<Guid, Mark>();
        foreach (Region region in RegionRecords)
        {
            if (region is null || !regions.TryAdd(region.Id, region))
            {
                throw new JsonException("The ladder contains a null region or duplicate region ID.");
            }

            foreach (Mark mark in region.Marks)
            {
                if (mark is null || !marks.TryAdd(mark.Id, mark))
                {
                    throw new JsonException("The ladder contains a null mark or duplicate mark ID.");
                }
            }
        }

        return (regions, marks);
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Template is null || Name is null || LongDescription is null || RegionRecords is null
            || connectedMarkIds is null || !double.IsFinite(LeftMargin) || !Enum.IsDefined(DefaultMarkStyle))
        {
            throw new JsonException("The ladder contains invalid metadata or references.");
        }

        var maps = BuildCanonicalMaps();
        registry = maps.Marks;
        // Assign directly to preserve the saved mark and region modes.
        activeRegion = activeRegionId is Guid regionId ? Resolve(maps.Regions, regionId) : null;
        attachedMark = attachedMarkId is Guid markId ? Resolve(maps.Marks, markId) : null;
        ConnectedMarks.AddRange(connectedMarkIds.Select(id => Resolve(maps.Marks, id)));
    }

    void IJsonOnSerializing.OnSerializing()
    {
        var maps = BuildCanonicalMaps();
        if (activeRegion is not null && !ReferenceEquals(maps.Regions.GetValueOrDefault(activeRegion.Id), activeRegion)
            || attachedMark is not null && !ReferenceEquals(maps.Marks.GetValueOrDefault(attachedMark.Id), attachedMark)
            || ConnectedMarks.Exists(mark => mark is null || !ReferenceEquals(maps.Marks.GetValueOrDefault(mark.Id), mark)))
        {
            throw new JsonException("Ladder references must point to the canonical regions and marks.");
        }
    }

    private static T Resolve<T>(Dictionary<Guid, T> objects, Guid id) where T : class =>
        objects.TryGetValue(id, out T? value) ? value : throw new JsonException($"Unknown ladder reference {id}.");
}
