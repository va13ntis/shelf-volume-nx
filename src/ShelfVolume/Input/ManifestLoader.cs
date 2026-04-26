using System.Globalization;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using ShelfVolume.Models;

namespace ShelfVolume.Input;

/// <summary>Loads part lists from CSV or Excel (first worksheet).</summary>
public static class ManifestLoader
{
    public static IReadOnlyList<PartInputRow> Load(string path, string? partPathColumn = null)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".csv" => LoadCsv(path, partPathColumn),
            ".xlsx" or ".xlsm" => LoadExcel(path, partPathColumn),
            _ => throw new NotSupportedException(
                $"Unsupported extension '{ext}'. Use .csv, .xlsx, or .xlsm.")
        };
    }

    static IReadOnlyList<PartInputRow> LoadCsv(string path, string? partPathColumn)
    {
        using var reader = new StreamReader(path);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            MissingFieldFound = null,
            BadDataFound = null
        });
        csv.Read();
        csv.ReadHeader();
        var headers = csv.HeaderRecord ?? Array.Empty<string>();
        var pathIdx = ResolvePathColumnIndex(headers, partPathColumn);
        var numberIdx = FindColumn(headers, "PartNumber", "Item", "ItemID", "ID");

        var rows = new List<PartInputRow>();
        while (csv.Read())
        {
            var p = csv.GetField(pathIdx)?.Trim();
            if (string.IsNullOrWhiteSpace(p)) continue;
            rows.Add(new PartInputRow
            {
                PartPath = p,
                PartNumber = numberIdx >= 0 ? csv.GetField(numberIdx)?.Trim() : null
            });
        }
        return rows;
    }

    static IReadOnlyList<PartInputRow> LoadExcel(string path, string? partPathColumn)
    {
        using var wb = new XLWorkbook(path);
        var ws = wb.Worksheets.FirstOrDefault()
                 ?? throw new InvalidOperationException("Workbook has no worksheets.");
        var range = ws.RangeUsed();
        if (range is null) return Array.Empty<PartInputRow>();

        var firstRow = range.FirstRow();
        var headers = new List<string>();
        foreach (var cell in firstRow.CellsUsed())
            headers.Add(cell.GetString().Trim());

        var pathCol = ResolvePathColumnIndex(headers.ToArray(), partPathColumn) + 1;
        var numberCol = FindColumn(headers.ToArray(), "PartNumber", "Item", "ItemID", "ID");
        var numberOneBased = numberCol >= 0 ? numberCol + 1 : -1;

        var rows = new List<PartInputRow>();
        foreach (var row in range.RowsUsed().Skip(1))
        {
            var p = row.Cell(pathCol).GetString().Trim();
            if (string.IsNullOrWhiteSpace(p)) continue;
            string? num = null;
            if (numberOneBased > 0)
                num = row.Cell(numberOneBased).GetString().Trim();
            rows.Add(new PartInputRow { PartPath = p, PartNumber = num });
        }
        return rows;
    }

    static int ResolvePathColumnIndex(string[] headers, string? explicitName)
    {
        if (!string.IsNullOrWhiteSpace(explicitName))
        {
            for (var i = 0; i < headers.Length; i++)
                if (headers[i].Equals(explicitName, StringComparison.OrdinalIgnoreCase))
                    return i;
            throw new InvalidOperationException($"Column '{explicitName}' not found in header row.");
        }

        var idx = FindColumn(headers, "PartPath", "Path", "File", "Filename", "FullPath", "PRT", "NXFile");
        if (idx < 0)
            throw new InvalidOperationException(
                "Could not detect part path column. Add a column named PartPath, Path, File, or Filename, " +
                "or pass --path-column explicitly.");
        return idx;
    }

    static int FindColumn(string[] headers, params string[] candidates)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            var h = headers[i];
            foreach (var c in candidates)
                if (h.Equals(c, StringComparison.OrdinalIgnoreCase))
                    return i;
        }
        return -1;
    }
}
