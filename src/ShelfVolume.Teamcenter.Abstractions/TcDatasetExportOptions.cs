namespace ShelfVolume.Teamcenter;

/// <summary>How to walk ItemRevision → Dataset → ImanFile for NX volumes.</summary>
public sealed class TcDatasetExportOptions
{
    /// <summary>ItemRevision relation names to scan for datasets (BMIDE / OOTB dependent).</summary>
    public string[] DatasetRelationNames { get; init; } =
    {
        "IMAN_specification",
        "IMAN_reference"
    };

    /// <summary>Optional filter: dataset business object type name must contain this substring (case-insensitive).</summary>
    public string? DatasetTypeContains { get; init; }

    /// <summary>Only download files whose original name ends with one of these (e.g. <c>.prt</c>).</summary>
    public string[] FileSuffixWhitelist { get; init; } = { ".prt" };

    /// <summary>Directory where FMS writes transient files before NX measurement.</summary>
    public string DownloadDirectory { get; init; } = Path.Combine(Path.GetTempPath(), "ShelfVolume", "TcDownloads");
}
