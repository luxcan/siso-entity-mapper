# SISO Entity Mapper

A Windows (WPF) workbook for tracking how each simulation system's entity types map to SISO entity types.
Free to download; not for commercial use.

One sheet per system (its entities, your custom columns, and each entity's SISO entity type with ranked autocomplete),
a SISO Entity List sheet (all of SISO-REF-010 plus your custom entries) and a read-only SISO Mapping sheet (for each SISO
type in use, which entities of every system map to it). Each entity maps to one SISO type or none; several may share one.
Systems import and export as CSV or Excel, and Export Mapping writes the file a simulation loads. Validate lists every
problem and jumps to its cell.
The app icon is the "Hub" design: the shared SISO type in the middle, each system's entities around it.

## Build And Test

```powershell
dotnet build SisoEntityMapper.sln -warnaserror
dotnet test SisoEntityMapper.sln
```

## Release (Standalone)

```powershell
.\scripts\Publish-Release.ps1
```

Runs the tests, publishes with `src/SisoEntityMapper.App/Properties/PublishProfiles/Standalone-win-x64.pubxml`, checks the
files and writes `artifacts/release/SisoEntityMapper-<version>-win-x64.zip`. The zip holds `SisoEntityMapper.exe` (one file
with the .NET runtime inside: runs on 64-bit Windows 10/11 without installing .NET), `Data/SISO-REF-010.xml`,
`Licenses/`, `THIRD-PARTY-NOTICES.md` and `ReadMe.txt` (instructions for users). Set the version in the App project
(`<Version>`). When the .NET SDK brings a newer runtime, refresh `Licenses/dotnet-*` from its runtime packs and the version
in the notices. The exe is not code-signed, so Windows SmartScreen asks users to confirm on first start.

## Workbook Files

Each workbook is one SQLite file encrypted with **SQLite3 Multiple Ciphers** (`SQLite3MC.PCLRaw.bundle` 2.7.1, MIT licence,
free for commercial and non-commercial use), default cipher ChaCha20-Poly1305. It was chosen over the SQLitePCLRaw-hosted
encryption bundles, which are deprecated from SQLitePCLRaw 3.0. The password is optional per workbook; when set, it is asked on every open and is never stored.
Settings (the last opened workbook, no password) are in `%LOCALAPPDATA%\SisoEntityMapper\settings.json`.

## Bundled SISO Entity List

The app ships `src/SisoEntityMapper.App/Data/SISO-REF-010.xml`, copied next to the executable. New workbooks import it.

| Version | Date | Entity types imported |
|---|---|---|
| SISO-REF-010-v37 | 2026-05-25 | 27,301 (1,987 marked deprecated) |

To update it, replace the file with a newer SISO-REF-010 XML, run the tests, and update this table.

SISO-REF-010 is reprinted with permission from SISO Inc. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licences Of Shipped Libraries

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) holds the full licence texts; the same files are in
`src/SisoEntityMapper.App/Licenses` and are copied next to the executable with the notices. When a package is updated,
replace its licence files from the new package (or its source at the matching release tag) and update the notices.
