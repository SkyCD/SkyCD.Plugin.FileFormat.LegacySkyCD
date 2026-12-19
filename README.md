[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Legacy SkyCD Formats

Old SkyCD versions kept your collection in a single `.scd` file: either a plain text list or a
binary file written by the original Visual Basic program. This plugin reads both of those layouts,
so a catalog from years ago opens in current SkyCD like any other catalog, and it can write them
back out when you need to hand the file to an old SkyCD install or keep an archive copy.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Legacy SkyCD Formats" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.LegacySkyCD.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the contents of `lib/net10.0/` into a new
   folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Opening a catalog

Choose **File → Open...** (`Ctrl+O`), set the file type list to **SkyCD Legacy Text Format** (or
**All supported files**) and pick a catalog such as `Games.scd`. Both legacy layouts are recognised
automatically: a file that starts with `# SkyCD File` is the old binary catalog, everything else is
read as the plain text catalog. To write one, choose **File → Save as...** (`F12`) and pick
**SkyCD Legacy Text Format** or **SkyCD Legacy Binary Format** in the file type list.

## What this plugin supports

Opening a `.scd` catalog:

- **Folders and entries**: the folder tree rebuilds from the stored paths, with entry names and
  sizes. A top-level name such as `C:` or `[Disc]` becomes a media (disc) entry, and a line that
  holds an `https://` address becomes a network entry under its host.
- **Text layout**: one entry per line, folders ending in a backslash and sizes stored as
  human-readable values such as `[1.5 KB]`. Lines starting with a hash sign are comments and
  are skipped.
- **Binary layout**: the node tree of the old binary catalog, decoded from its Windows-1252 strings.

Saving a `.scd` catalog:

- **SkyCD Legacy Text Format** writes the text layout: one entry per line, folders ending in a
  backslash, for example `[Disk]\Games\[1.5 KB] Readme.txt`, stored as UTF-8 text.
- **SkyCD Legacy Binary Format** writes the old binary layout in Windows-1252. It is a write-only
  format choice; existing binary files are still opened through the text format entry, which
  detects the `# SkyCD File` header and reads them with the binary layout reader.
- Both formats store entry paths and sizes only. When you choose a save destination, SkyCD shows a
  **Save Loss Warning** listing the catalog data the format would drop and the entry names, sizes
  or characters it cannot keep. Choose **Yes, Save** to continue or **No, Do Not Save** and pick
  another format.

Not supported:

- **Catalog data beyond paths and sizes**: entry properties, tags, statuses, locations and virtual
  collections are not written; the warning lists them.
- **Names the old layout cannot hold**: a path the text layout would read as a comment, a name with
  a NUL character, or a name too long for the binary field limit stops the save with an error
  instead of a half-written catalog.
- **Characters outside Windows-1252 in binary saves**: the binary format replaces them, and the
  warning lists the affected names.

## License

[MIT](LICENSE). The extracted legacy SkyCD source code retains its original BSD-3-Clause notice, shipped as [LEGACY-NOTICES.txt](LEGACY-NOTICES.txt).

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK; check out [SkyCD](https://github.com/SkyCD/SkyCD) at `main`
  under `.host/SkyCD` (or point the MSBuild property `SkyCDHostRoot` at that checkout);
  restore requires access to the SkyCD GitHub Packages feed. The tests that use the historical
  `gamez.scd` fixture need that host checkout.
- Build and test: `dotnet build SkyCD.Plugin.FileFormat.LegacySkyCD.slnx -c Release` and `dotnet test SkyCD.Plugin.FileFormat.LegacySkyCD.slnx -c Release --no-build`.

The original Visual Basic implementation remains in Git history and historical releases.
This repository retains its [MIT license](LICENSE). The extracted SkyCD source is accompanied
by its [copyright and license notice](LEGACY-NOTICES.txt).