using System.CommandLine;
using ShelfVolume.Input;
using ShelfVolume.Models;
using ShelfVolume.Nx;
using ShelfVolume.Output;

namespace ShelfVolume;

static class Program
{
    static async Task<int> Main(string[] args)
    {
        var input = new Option<FileInfo>(
            aliases: new[] { "--input", "-i" },
            description: "Manifest file (.csv, .xlsx, .xlsm) listing NX part paths.")
        { IsRequired = true };

        var output = new Option<FileInfo>(
            aliases: new[] { "--output", "-o" },
            description: "Output CSV path.")
        { IsRequired = true };

        var pathColumn = new Option<string?>(
            "--path-column",
            description: "Header name for the part file path column (auto-detected if omitted).");

        var nxRoot = new Option<string?>(
            "--nx-root",
            description: "NX install root (folder containing run_journal.exe). Overrides UGII_ROOT_DIR.");

        var journal = new Option<FileInfo?>(
            "--journal",
            description: "Path to ShelfMeasure.vb (defaults to journals next to this executable).");

        var mock = new Option<bool>(
            "--mock",
            description: "Do not call NX; emit placeholder measurements for pipeline testing.");

        var root = new RootCommand(
            "ShelfVolume: batch-estimate solid volume and axis-aligned shelf cuboid from a list of NX .prt files.")
        {
            input, output, pathColumn, nxRoot, journal, mock
        };

        root.SetHandler(RunAsync, input, output, pathColumn, nxRoot, journal, mock);
        return await root.InvokeAsync(args);
    }

    static async Task RunAsync(
        FileInfo input,
        FileInfo output,
        string? pathColumn,
        string? nxRoot,
        FileInfo? journal,
        bool mock)
    {
        var rows = ManifestLoader.Load(input.FullName, pathColumn);
        if (rows.Count == 0)
        {
            Console.Error.WriteLine("Manifest contains no rows.");
            return;
        }

        IReadOnlyList<PartMeasureResult> measured;
        if (mock)
            measured = MockMeasure(rows);
        else
        {
            var root = NxJournalRunner.ResolveNxRoot(nxRoot);
            var journalPath = journal?.FullName
                ?? Path.Combine(AppContext.BaseDirectory, "journals", "ShelfMeasure.vb");
            var runner = new NxJournalRunner(root, journalPath);
            measured = await runner.MeasureAsync(rows).ConfigureAwait(false);
        }

        if (measured.Count != rows.Count)
            Console.Error.WriteLine(
                $"Warning: NX returned {measured.Count} rows for {rows.Count} inputs; merging by index where possible.");

        var merged = Merge(rows, measured);
        await ResultWriter.WriteCsvAsync(merged, output.FullName).ConfigureAwait(false);
        Console.WriteLine($"Wrote {output.FullName}");
    }

    static IReadOnlyList<PartMeasureResult> Merge(
        IReadOnlyList<PartInputRow> inputs,
        IReadOnlyList<PartMeasureResult> nx)
    {
        var list = new List<PartMeasureResult>(inputs.Count);
        for (var i = 0; i < inputs.Count; i++)
        {
            var inp = inputs[i];
            PartMeasureResult? m = i < nx.Count ? nx[i] : null;
            var pathMatch = m is not null
                            && string.Equals(m.PartPath, inp.PartPath, StringComparison.OrdinalIgnoreCase);
            if (m is null || !pathMatch)
            {
                list.Add(new PartMeasureResult
                {
                    PartPath = inp.PartPath,
                    PartNumber = inp.PartNumber,
                    SolidVolumeMm3 = null,
                    ShelfBoundingVolumeMm3 = null,
                    BoxLengthXmm = null,
                    BoxLengthYmm = null,
                    BoxLengthZmm = null,
                    Status = "Mismatch",
                    Detail = "NX row missing or path mismatch"
                });
                continue;
            }

            list.Add(new PartMeasureResult
            {
                PartPath = inp.PartPath,
                PartNumber = inp.PartNumber ?? m.PartNumber,
                SolidVolumeMm3 = m.SolidVolumeMm3,
                ShelfBoundingVolumeMm3 = m.ShelfBoundingVolumeMm3,
                BoxLengthXmm = m.BoxLengthXmm,
                BoxLengthYmm = m.BoxLengthYmm,
                BoxLengthZmm = m.BoxLengthZmm,
                Status = m.Status,
                Detail = m.Detail
            });
        }
        return list;
    }

    static IReadOnlyList<PartMeasureResult> MockMeasure(IReadOnlyList<PartInputRow> rows)
    {
        var rnd = new Random(1);
        var list = new List<PartMeasureResult>(rows.Count);
        foreach (var r in rows)
        {
            var lx = 100 + rnd.NextDouble() * 50;
            var ly = 80 + rnd.NextDouble() * 40;
            var lz = 60 + rnd.NextDouble() * 30;
            var box = lx * ly * lz;
            var solid = box * (0.55 + rnd.NextDouble() * 0.25);
            list.Add(new PartMeasureResult
            {
                PartPath = r.PartPath,
                PartNumber = r.PartNumber,
                SolidVolumeMm3 = solid,
                ShelfBoundingVolumeMm3 = box,
                BoxLengthXmm = lx,
                BoxLengthYmm = ly,
                BoxLengthZmm = lz,
                Status = "Mock",
                Detail = "NX not invoked (--mock)"
            });
        }
        return list;
    }
}
