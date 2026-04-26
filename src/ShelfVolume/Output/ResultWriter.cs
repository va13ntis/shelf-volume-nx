using System.Globalization;
using ShelfVolume.Models;

namespace ShelfVolume.Output;

public static class ResultWriter
{
    public static async Task WriteCsvAsync(
        IEnumerable<PartMeasureResult> rows,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        await using var sw = new StreamWriter(outputPath);
        await sw.WriteLineAsync(
            "PartPath,PartNumber,SolidVolumeMm3,ShelfBoundingVolumeMm3,ShelfBoundingBoxLxMm,ShelfBoundingBoxLyMm,ShelfBoundingBoxLzMm,Status,Detail");
        foreach (var r in rows)
        {
            await sw.WriteLineAsync(string.Join(",", new[]
            {
                Csv(r.PartPath),
                Csv(r.PartNumber ?? ""),
                F(r.SolidVolumeMm3),
                F(r.ShelfBoundingVolumeMm3),
                F(r.BoxLengthXmm),
                F(r.BoxLengthYmm),
                F(r.BoxLengthZmm),
                Csv(r.Status),
                Csv(r.Detail ?? "")
            }));
        }
    }

    static string F(double? v) =>
        v is null ? "" : v.Value.ToString("0.###", CultureInfo.InvariantCulture);

    static string Csv(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "\"\"";
        var need = s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r');
        if (!need) return s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
}
