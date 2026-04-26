namespace ShelfVolume.Teamcenter;

/// <summary>One row: Teamcenter ItemRevision UID plus optional label for downstream CSV.</summary>
public sealed class TcItemRevisionRequest
{
    /// <summary>Teamcenter UID of the ItemRevision (or Item—prefer ItemRevision for datasets).</summary>
    public string ItemRevisionUid { get; init; } = "";

    /// <summary>Optional echo field (item_id, name, etc.).</summary>
    public string? PartNumber { get; init; }
}
