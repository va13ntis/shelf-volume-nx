namespace ShelfVolume.Teamcenter;

/// <summary>Result of resolving and downloading a native CAD file for one request.</summary>
public sealed class TcResolvedNativeFile
{
    public string ItemRevisionUid { get; init; } = "";
    public string? PartNumber { get; init; }

    /// <summary>Local path suitable for passing to NX Open / run_journal.</summary>
    public string? LocalPath { get; init; }

    public required string Status { get; init; }
    public string? Detail { get; init; }
}
