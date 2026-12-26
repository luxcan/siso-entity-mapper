# SISO Entity Mapper

A Windows app that helps you keep track of different simulation systems against SISO entity types (SISO-REF-010).
Free to download; not for commercial use.

## What It Does

- **Map each system's entities.** One sheet per system lists its entities. Type a SISO entity type and autocomplete
  suggests matches from the full SISO-REF-010 list, with the country on each.
- **See where systems disagree.** The SISO Mapping sheet shows, for every SISO type in use, which entities of each system
  maps to it and which systems have none. Validate lists every problem and jumps to it.
- **Bring systems in and take them out.** Import a system's entities from CSV or Excel; Export writes every entity and
  column, with its SISO Kind, Domain and Category, to one Excel sheet.
- **Add what SISO doesn't list.** Custom entries sit beside the SISO list and can be mapped like any other.

Each workbook is one file on your computer, with an optional password that encrypts it. The app never goes online.

## Download

Get `SisoEntityMapper.exe` from the [latest release](https://github.com/luxcan/siso-entity-mapper/releases/latest) and run it:
one file, nothing to install, on 64-bit Windows 10 or 11 (.NET, the SISO entity list and the licence texts are inside). It is
not code-signed, so Windows SmartScreen may say "Windows protected your PC": choose More info, then Run anyway. Help › About
links to the releases page, so you can check for a newer version.

## Build And Test

Needs the .NET 10 SDK.

```powershell
dotnet build SisoEntityMapper.sln -warnaserror
dotnet test SisoEntityMapper.sln
```

## Release (Standalone)

```powershell
.\scripts\Publish-Release.ps1
```

Runs the tests, publishes with `src/SisoEntityMapper.App/Properties/PublishProfiles/Standalone-win-x64.pubxml`, checks that
nothing but the exe was published, and writes `artifacts/release/<version>/SisoEntityMapper.exe` with its SHA-256. That one
file is the whole release: the .NET runtime (runs on 64-bit Windows 10/11 without installing .NET), the SISO-REF-010 list and
the licence texts are inside it. Upload it as the GitHub release's only asset; the release notes carry the user instructions.
Set the version in the App project (`<Version>`). When the .NET SDK brings a newer runtime, refresh `Licenses/dotnet-*` from
its runtime packs and the version in the notices. The exe is not code-signed, so Windows SmartScreen asks users to confirm on
first start.

## Workbook Files

Each workbook is one SQLite file, saved wherever you choose. The password is optional per workbook. With one, the file is
encrypted with **SQLite3 Multiple Ciphers** (`SQLite3MC.PCLRaw.bundle` 2.7.1, MIT licence, free for commercial and
non-commercial use), cipher AEGIS-256 with an Argon2id key (19 MiB, 2 passes), and the password is asked on every open
and never stored; without one, it is a plain SQLite file. SQLite3 Multiple Ciphers was chosen over the SQLitePCLRaw-hosted
encryption bundles, which are deprecated from SQLitePCLRaw 3.0.
Workbooks protected with version 0.2.2 or earlier (ChaCha20-Poly1305) do not open: remove their password in that version
first, then add it again after upgrading.
Settings are in `%LOCALAPPDATA%\SisoEntityMapper\settings.json`: the last opened workbook, whether the Details pane was open,
the dark theme, and the Export dialog's columns when "Remember These Columns" is ticked. Never a password.

## Bundled SISO Entity List

The app ships `src/SisoEntityMapper.App/Data/SISO-REF-010.xml` inside the executable, and new workbooks import it. To use a
newer list in a workbook, choose File › Import From SISO-REF-010 XML.

| Version | Date | Entity types imported |
|---|---|---|
| SISO-REF-010-v38 | 2026-11-16 | 27,716 (2,011 marked deprecated) |

To update it, replace the file with a newer SISO-REF-010 XML, run the tests, and update this table.

SISO-REF-010 is reprinted with permission from SISO Inc. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licences Of Shipped Libraries

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) holds the full licence texts; the same files are in
`src/SisoEntityMapper.App/Licenses`. Both are embedded in the executable and shown by Help › About › Third-Party Notices. When a package is updated,
replace its licence files from the new package (or its source at the matching release tag) and update the notices.
