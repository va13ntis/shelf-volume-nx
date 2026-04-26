using System.Diagnostics;
using ShelfVolume.Models;

namespace ShelfVolume.Nx;

/// <summary>
/// Runs the shipped VB journal inside NX via run_journal.exe (no compile-time NXOpen dependency).
/// Requires NX installed; set UGII_ROOT_DIR or pass --nx-root.
/// </summary>
public sealed class NxJournalRunner
{
    readonly string _nxRoot;
    readonly string _journalPath;

    public NxJournalRunner(string nxRoot, string journalPath)
    {
        _nxRoot = nxRoot.TrimEnd('\\', '/');
        _journalPath = journalPath;
    }

    public static string ResolveNxRoot(string? overrideRoot)
    {
        if (!string.IsNullOrWhiteSpace(overrideRoot))
            return Path.GetFullPath(overrideRoot);

        var r = Environment.GetEnvironmentVariable("UGII_ROOT_DIR")
                ?? Environment.GetEnvironmentVariable("UGII_BASE_DIR");
        if (string.IsNullOrWhiteSpace(r))
            throw new InvalidOperationException(
                "NX installation not found. Set UGII_ROOT_DIR (or UGII_BASE_DIR), or pass --nx-root.");
        return r.TrimEnd('\\', '/');
    }

    /// <summary>Writes job file, runs journal, returns rows in the same order as <paramref name="rows"/>.</summary>
    public async Task<IReadOnlyList<PartMeasureResult>> MeasureAsync(
        IReadOnlyList<PartInputRow> rows,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_journalPath))
            throw new FileNotFoundException("NX journal not found.", _journalPath);

        var runJournal = Path.Combine(_nxRoot, "run_journal.exe");
        if (!File.Exists(runJournal))
            throw new FileNotFoundException(
                $"run_journal.exe not found under '{_nxRoot}'. Verify NX root (UGII_ROOT_DIR).",
                runJournal);

        var tempDir = Path.Combine(Path.GetTempPath(), "ShelfVolume");
        Directory.CreateDirectory(tempDir);
        var jobFile = Path.Combine(tempDir, $"job_{Guid.NewGuid():N}.txt");
        var outCsv = Path.Combine(tempDir, $"out_{Guid.NewGuid():N}.csv");

        await using (var sw = new StreamWriter(jobFile))
        {
            await sw.WriteLineAsync($"OUT={outCsv}");
            foreach (var row in rows)
                await sw.WriteLineAsync($"PART={row.PartPath}");
        }

        var psi = new ProcessStartInfo
        {
            FileName = runJournal,
            Arguments = Quote(_journalPath),
            WorkingDirectory = _nxRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.Environment["SHELF_JOB_FILE"] = jobFile;

        using var proc = new Process { StartInfo = psi };
        if (!proc.Start())
            throw new InvalidOperationException("Failed to start run_journal.exe");

        await proc.WaitForExitAsync(cancellationToken);
        var std = proc.StandardOutput.ReadToEnd();
        var err = proc.StandardError.ReadToEnd();

        if (proc.ExitCode != 0)
            throw new InvalidOperationException(
                $"run_journal exited with code {proc.ExitCode}. stderr:\n{err}");

        if (!File.Exists(outCsv))
            throw new InvalidOperationException(
                $"Journal did not produce output '{outCsv}'. stdout:\n{std}\nstderr:\n{err}");

        return ParseNxCsvOrdered(outCsv);
    }

    static string Quote(string path) => $"\"{path.TrimEnd('\\')}\"";

    static IReadOnlyList<PartMeasureResult> ParseNxCsvOrdered(string path)
    {
        var list = new List<PartMeasureResult>();
        using var reader = new StreamReader(path);
        _ = reader.ReadLine();
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var parts = SplitCsvLine(line);
            if (parts.Count < 8) continue;

            // PartPath,PartNumber,SolidVolumeMm3,ShelfBoundingVolumeMm3,Lx,Ly,Lz,Status,Detail
            var partPath = parts[0];
            double? d(string v) => double.TryParse(v, out var x) ? x : null;
            list.Add(new PartMeasureResult
            {
                PartPath = partPath,
                PartNumber = string.IsNullOrEmpty(parts[1]) ? null : parts[1],
                SolidVolumeMm3 = d(parts[2]),
                ShelfBoundingVolumeMm3 = d(parts[3]),
                BoxLengthXmm = d(parts[4]),
                BoxLengthYmm = d(parts[5]),
                BoxLengthZmm = d(parts[6]),
                Status = parts[7],
                Detail = parts.Count > 8 ? parts[8] : null
            });
        }
        return list;
    }

    static List<string> SplitCsvLine(string line)
    {
        var list = new List<string>();
        var cur = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        cur.Append('"');
                        i++;
                    }
                    else quoted = false;
                }
                else cur.Append(c);
            }
            else
            {
                if (c == '"') quoted = true;
                else if (c == ',')
                {
                    list.Add(cur.ToString());
                    cur.Clear();
                }
                else cur.Append(c);
            }
        }
        list.Add(cur.ToString());
        return list;
    }
}
