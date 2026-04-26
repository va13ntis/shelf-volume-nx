# ShelfVolume — NX batch shelf sizing (and Teamcenter hooks)

ShelfVolume is a small **.NET 8** toolchain that:

1. Reads a **manifest** of Siemens NX part files (`.csv`, `.xlsx`, or `.xlsm`).
2. For each part, asks NX (via a **VB journal** and `run_journal.exe`) for:
   - **Solid volume** (sum of solid body mass properties, mm³).
   - **Shelf bounding volume** — the volume of the **axis-aligned bounding box** that contains all solid bodies (mm³), plus box lengths (mm). This is a conservative “storage cuboid” estimate, not an optimized packing layout.
3. Writes a **results CSV** suitable for storage planning or downstream reporting.

Optional **Teamcenter 12** libraries resolve **ItemRevision UIDs** to downloaded **`.prt`** paths (SOA four-tier or Rich Client), so you can feed Teamcenter-managed files into the same manifest.

---

## Repository layout

| Path | Description |
|------|-------------|
| `ShelfVolume.sln` | Visual Studio / `dotnet` solution. |
| `src/ShelfVolume/` | Console application (`ShelfVolume`), NX journal runner, CSV/Excel input, CSV output. |
| `src/ShelfVolume/journals/ShelfMeasure.vb` | NX journal executed inside NX; performs measurements. |
| `src/ShelfVolume.Teamcenter.Abstractions/` | DTOs and options for Teamcenter export (`TcAuthOptions`, `TcItemRevisionRequest`, …). |
| `src/ShelfVolume.Teamcenter.Integration/` | SOA four-tier session + Rich Client (`ClientX`) bridge + dataset → `.prt` download helper. |
| `sample-manifest.csv` | Tiny example manifest for `--mock` runs. |

---

## Prerequisites

### Always

- **[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)** on Windows (the NX journal path is oriented to Windows paths and `run_journal.exe`).

### For real NX measurements (not `--mock`)

- **Siemens NX** installed and licensed (a session uses NX while the journal runs).
- Environment variable **`UGII_ROOT_DIR`** or **`UGII_BASE_DIR`** pointing at the NX installation root (the folder that contains **`run_journal.exe`**), **or** pass **`--nx-root`** on the command line.
- Manifest paths must be **valid `.prt` files on disk** (native paths or files already exported to a cache folder).

### For Teamcenter export (optional)

- Teamcenter **soa_client** .NET assemblies on disk (same family as Siemens **HelloTeamcenter**).
- Set **`TEAMCENTER_SOA_NET_LIBS`** to that folder **before** building `ShelfVolume.Teamcenter.Integration`, if you want the SOA/Rich Client code paths to compile (see [Teamcenter integration build](#teamcenter-integration-build)).

---

## Build

From the repository root:

```powershell
dotnet build .\ShelfVolume.sln -c Release
```

Outputs:

- `src\ShelfVolume\bin\Release\net8.0\ShelfVolume.dll` (and `ShelfVolume.exe` when published as an executable host).
- `src\ShelfVolume\bin\Release\net8.0\journals\ShelfMeasure.vb` — copied next to the built app for the default journal path.

To produce a **self-contained folder** you can copy to a workstation:

```powershell
dotnet publish .\src\ShelfVolume\ShelfVolume.csproj -c Release -o .\publish\ShelfVolume --self-contained false
```

Use `--self-contained true` and a runtime identifier (for example `-r win-x64`) if you need a machine without the shared .NET 8 runtime.

---

## Running ShelfVolume (CLI)

The entry point is the **`ShelfVolume`** project. Invoke it with `dotnet run` during development, or run the built **`ShelfVolume.exe`** after `publish`.

### Command-line options

| Option | Short | Required | Description |
|--------|-------|----------|-------------|
| `--input` | `-i` | Yes | Manifest file: `.csv`, `.xlsx`, or `.xlsm`. |
| `--output` | `-o` | Yes | Output CSV path. |
| `--path-column` | | No | Explicit header name for the column that contains the **full path** to each `.prt`. If omitted, the loader tries common names (see [Manifest format](#manifest-format)). |
| `--nx-root` | | No | NX install root (directory containing **`run_journal.exe`**). Overrides **`UGII_ROOT_DIR`** / **`UGII_BASE_DIR`**. |
| `--journal` | | No | Full path to **`ShelfMeasure.vb`**. Default: `journals\ShelfMeasure.vb` next to the application base directory. |
| `--mock` | | No | If set, **NX is not started**; placeholder volumes are written so you can test manifests and pipelines. |

Show built-in help:

```powershell
dotnet run --project .\src\ShelfVolume\ShelfVolume.csproj -- --help
```

### Example: mock mode (no NX)

Useful on build agents or laptops without NX:

```powershell
dotnet run --project .\src\ShelfVolume\ShelfVolume.csproj -c Release -- `
  --mock `
  --input .\sample-manifest.csv `
  --output .\out-mock.csv
```

### Example: real NX batch

1. Ensure **`UGII_ROOT_DIR`** (or **`UGII_BASE_DIR`**) is set in the shell, **or** pass **`--nx-root`**.
2. Ensure every **`Path`** in the manifest points to an existing `.prt`.

```powershell
$env:UGII_ROOT_DIR = "D:\Siemens\NXBIN"   # example only — use your real NX root

dotnet run --project .\src\ShelfVolume\ShelfVolume.csproj -c Release -- `
  --input .\parts.csv `
  --output .\shelf-report.csv
```

If `run_journal.exe` is not directly under the root you pass, adjust **`--nx-root`** until this file exists:

`<nx-root>\run_journal.exe`

The process also sets environment variable **`SHELF_JOB_FILE`** for the journal (see [NX journal and job file](#nx-journal-and-job-file)).

### Example: explicit path column

If your spreadsheet uses a non-standard column name:

```powershell
dotnet run --project .\src\ShelfVolume\ShelfVolume.csproj -c Release -- `
  --input .\parts.xlsx `
  --output .\shelf-report.csv `
  --path-column "FullPathToPrt"
```

---

## Manifest format

### Supported files

- **`.csv`** — UTF-8 recommended; first row is headers.
- **`.xlsx` / `.xlsm`** — first worksheet is read; first row is headers.

### Path column (required)

The loader looks for a column whose header matches one of (case-insensitive):

`PartPath`, `Path`, `File`, `Filename`, `FullPath`, `PRT`, `NXFile`

If none match, pass **`--path-column`** with your exact header text.

### Optional identifier column

If present, one of these headers is copied into the output as **`PartNumber`**:

`PartNumber`, `Item`, `ItemID`, `ID`

### Minimal CSV example

```csv
PartNumber,Path
0001,D:\Vault\parts\0001.prt
0002,D:\Vault\parts\0002.prt
```

The repository includes **`sample-manifest.csv`** for quick tests.

---

## Output CSV

The report is always CSV with this header:

`PartPath,PartNumber,SolidVolumeMm3,ShelfBoundingVolumeMm3,ShelfBoundingBoxLxMm,ShelfBoundingBoxLyMm,ShelfBoundingBoxLzMm,Status,Detail`

| Column | Meaning |
|--------|---------|
| `SolidVolumeMm3` | Sum of solid body volumes from NX mass properties (mm³). |
| `ShelfBoundingVolumeMm3` | Product of axis-aligned box side lengths enclosing all solids (mm³). |
| `ShelfBoundingBoxL*` | Box side lengths in mm (absolute coordinate extents). |
| `Status` | `Ok`, `Mock` (if `--mock`), `NoSolid`, `MissingFile`, `Error`, `Mismatch`, etc. |
| `Detail` | Human-readable explanation when status is not `Ok`. |

---

## NX journal and job file

### How the host invokes NX

1. **`ShelfVolume.exe`** writes a small **job file** under `%TEMP%\ShelfVolume\` with:
   - `OUT=<path to temporary output csv>`
   - One line per part: `PART=<absolute path to .prt>`
2. It starts **`run_journal.exe`** from the NX root, with the VB journal path as the argument.
3. It sets **`SHELF_JOB_FILE`** to the job file path so the journal knows what to read.

### Journal responsibilities (`ShelfMeasure.vb`)

- Read **`SHELF_JOB_FILE`**.
- For each **`PART=`** line: open the part, find solid bodies, compute bounding box union and mass-property volume, append one CSV row, close the part.
- Write the CSV to the **`OUT=`** path.

If **`run_journal`** does not inherit environment variables in your deployment, adapt **`NxJournalRunner`** to pass the job path via **`run_journal` `-args`** (documented in NX help) and read arguments from the journal instead of **`SHELF_JOB_FILE`**.

---

## Teamcenter integration (optional)

The Teamcenter pieces **do not** replace NX; they help you **get `.prt` files onto disk** (or into a temp folder) from **ItemRevision UIDs**, then you point ShelfVolume at those paths.

### NuGet / assemblies

Siemens ships .NET SOA client libraries with Teamcenter (historically in **`soa_client.zip`** / **`HelloTeamcenter`**). Assembly names vary by release (**`Teamcenter.Soa.Client.dll`** vs legacy **`TcSoaClient.dll`**). This solution supports **both layouts** via conditional references.

### Teamcenter integration build

Set **`TEAMCENTER_SOA_NET_LIBS`** to the directory that contains the client DLLs, then build:

```powershell
$env:TEAMCENTER_SOA_NET_LIBS = "C:\Siemens\Teamcenter12\soa_client\net\libs"   # example

dotnet build .\ShelfVolume.sln -c Release
```

The project **`ShelfVolume.Teamcenter.Integration`** defines:

- **`TEAMCENTER_SDK`** when **`Teamcenter.Soa.Client.dll`** *or* **`TcSoaClient.dll`** exists in that folder.
- **`TEAMCENTER_CLIENTX`** when **`Teamcenter.ClientX.dll`** exists (Rich Client bridge).

If the variable is **not** set, the Teamcenter projects still **build**, but the NX-export APIs throw **`PlatformNotSupportedException`** with instructions to set the variable and rebuild.

### SOA four-tier (standalone / batch server)

Typical use: a service account logs into the web tier, downloads datasets, then you build a ShelfVolume manifest from the returned paths.

API surface:

- **`TcFourTierSoaSession`** — constructs **`Connection`**, calls **`SessionService.Login`**, exposes **`NativeConnection`**, **`Dispose`** calls **`Logout`**.
- **`TcNxDatasetExporter.ExportForFourTierAsync`** — wraps session lifetime and downloads **`.prt`** (by default) for each **`TcItemRevisionRequest`**.

Configure:

- **`TcAuthOptions`** — `ServerUrl` (for example `http://tcweb:7001/tc`), user, password, group, role, discriminator.
- **`TcDatasetExportOptions`** — download directory, relation names (default `IMAN_specification`, `IMAN_reference`), optional dataset type filter, file suffix whitelist (default `.prt`).

**Site-specific:** relation names, dataset business types, and ItemRevision types depend on **BMIDE** and your data model. Adjust **`TcDatasetExportOptions`** accordingly.

### Rich Client / ClientX (.NET inside Teamcenter)

Use when your code runs **inside** the Teamcenter Rich Client (or another host that has already established a **`Teamcenter.ClientX.Session`**).

- **`TcRichClientSoa.GetNativeConnection()`** — returns the active SOA **`Connection`**.
- **`TcNxDatasetExporter.ExportForRichClientAsync`** — uses that connection (no login in this helper).

### Chaining Teamcenter → ShelfVolume

Conceptual flow:

1. Build a list of **`TcItemRevisionRequest`** (UID + optional label).
2. Call **`TcNxDatasetExporter.ExportForFourTierAsync`** or **`ExportForRichClientAsync`**.
3. For each **`TcResolvedNativeFile`** with **`Status == "Ok"`**, emit a row **`Path = LocalPath`** (and optional **`PartNumber`**) into a new CSV.
4. Run **ShelfVolume** with **`--input`** set to that CSV.

There is not yet a single combined executable in this repository; wiring step 3–4 in one host app or script is straightforward.

---

## Architecture (high level)

```mermaid
flowchart LR
  subgraph inputs [Inputs]
    M[Manifest CSV or Excel]
    TC[Optional Teamcenter SOA or ClientX]
  end
  subgraph nx [NX batch]
    J[ShelfMeasure.vb via run_journal.exe]
  end
  subgraph out [Output]
    R[Results CSV]
  end
  M --> SV[ShelfVolume CLI]
  TC --> M
  SV --> J
  J --> SV
  SV --> R
```

---

## Troubleshooting

| Symptom | Things to check |
|---------|-------------------|
| `NX installation not found` | Set **`UGII_ROOT_DIR`** / **`UGII_BASE_DIR`** or **`--nx-root`**. |
| `run_journal.exe not found` | **`--nx-root`** must be the NX **root** that actually contains **`run_journal.exe`** (layout differs by NX version). |
| `run_journal exited with code ...` | Run the same journal manually from a Teamcenter/NX command shell; inspect **`stderr`** printed by ShelfVolume. |
| Journal never writes **`OUT=`** CSV | Confirm **`SHELF_JOB_FILE`** is visible to the journal process; try **`-args`** as noted above. |
| `Unsupported extension` | Only **`.csv`**, **`.xlsx`**, **`.xlsm`** are supported. |
| `Could not detect part path column` | Add **`--path-column`** or rename the header to one of the [recognized names](#manifest-format). |
| Teamcenter build still stubs | **`TEAMCENTER_SOA_NET_LIBS`** must be set **before** `dotnet build` so MSBuild can see the DLLs; then rebuild **Integration**. |
| SOA compile errors after enabling SDK | Compare with your **HelloTeamcenter** sample for the same TC version; SOA API surface and namespaces are version-sensitive. |

---

## Licenses and trademarks

Siemens NX, Teamcenter, and related logos are trademarks of Siemens Digital Industries Software. This repository is **sample / integration scaffolding**; you must comply with your Siemens license agreements when running NX, Teamcenter, or SOA clients.

---

## See also

- Siemens documentation: **HelloTeamcenter** (SOA client sample), **Recording / running journals**, **Launching NX** (`UGII_ROOT_DIR`, batch).
- In-repo journal: **`src/ShelfVolume/journals/ShelfMeasure.vb`** (comments describe the job file format).
