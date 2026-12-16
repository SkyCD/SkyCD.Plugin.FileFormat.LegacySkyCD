[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Legacy SkyCD Formats

Old SkyCD versions kept your collection in a single `.scd` file — either a plain text list or a
binary file written by the original Visual Basic program. This plugin reads both of those layouts,
so a catalog from years ago opens in current SkyCD like any other catalog, and it can write them
back out when you need to hand the file to an old SkyCD install or keep an archive copy.

![SkyCD Options dialog with the Plugins page open after installing the plugin](.github/images/SkyCD.Plugin.FileFormat.LegacySkyCD-options.png)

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

## Usage

1. Find an old catalog file, for example `Games.scd` from an older SkyCD installation.
2. Choose **File → Open…**, set the filter to **All supported files** (or `*.scd`) and pick the
   file. SkyCD rebuilds the catalog: folders and files appear in the tree with their names and sizes.
3. Both legacy layouts are recognised automatically — a file that starts with `# SkyCD File` is the
   old VB6 binary catalog, everything else is read as the plain text catalog.
4. To write a legacy file, choose **File → Save As…**, type a name such as `Games.scd` and pick
   **SkyCD Legacy Text Format** or **SkyCD Legacy Binary Format** in the file type list.
5. If your catalog holds data the old format cannot keep — extra properties, tags, or characters
   outside the legacy Windows-1252 code page — SkyCD first shows a **Save Loss Warning** listing
   what would be dropped. Choose **Yes, Save** to continue or **No, Do Not Save** and pick another
   format.
6. The text file you get holds one entry per line, folders ending in a backslash, for example
   `[Disk]\Games\[1.5 KB] Readme.txt`. When an entry cannot be written to the old format at all —
   a path the text layout would read as a comment, a name too long for the binary field limit —
   SkyCD stops before writing and tells you to rename the entry or pick another format.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.LegacySkyCD/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: .NET 10; check out [SkyCD](https://github.com/SkyCD/SkyCD) at `main`
  under `.host/SkyCD` (or point the MSBuild property `SkyCDHostRoot` at that checkout);
  restore requires access to the SkyCD GitHub Packages feed. The tests that use the historical
  `gamez.scd` fixture need that host checkout.
- Build and test: `dotnet build SkyCD.slnx -c Release` and `dotnet test SkyCD.slnx -c Release --no-build`.

The original Visual Basic implementation remains in Git history and historical releases.
This repository retains its [MIT license](LICENSE). The extracted SkyCD source is accompanied
by its [copyright and license notice](THIRD-PARTY-NOTICES.txt).