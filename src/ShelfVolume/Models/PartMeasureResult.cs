namespace ShelfVolume.Models;

public sealed class PartMeasureResult
{
    public required string PartPath { get; init; }
    public string? PartNumber { get; init; }

    /// <summary>Sum of solid body volumes from NX mass properties (mm³).</summary>
    public double? SolidVolumeMm3 { get; init; }

    /// <summary>Axis-aligned bounding box volume enclosing all solid bodies (mm³).</summary>
    public double? ShelfBoundingVolumeMm3 { get; init; }

    public double? BoxLengthXmm { get; init; }
    public double? BoxLengthYmm { get; init; }
    public double? BoxLengthZmm { get; init; }

    public required string Status { get; init; }
    public string? Detail { get; init; }
}
