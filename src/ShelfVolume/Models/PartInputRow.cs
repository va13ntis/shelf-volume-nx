namespace ShelfVolume.Models;

/// <summary>One row from the user manifest (CSV or Excel).</summary>
public sealed class PartInputRow
{
    /// <summary>Absolute or UNC path to an NX part file (.prt).</summary>
    public string PartPath { get; init; } = "";

    /// <summary>Optional business identifier echoed to output.</summary>
    public string? PartNumber { get; init; }
}
