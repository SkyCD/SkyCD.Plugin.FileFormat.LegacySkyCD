using SkyCD.SDK.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.LegacySkyCD;
using Xunit;
using SkyCD.SDK.Capabilities.Catalog;
using static SkyCD.LegacyFormats.Tests.LegacyScdTestFiles;

namespace SkyCD.LegacyFormats.Tests;

public class LegacyScdPluginTests
{
    [Theory]
    [InlineData("legacy-scd")]
    [InlineData("legacy-scd-binary")]
    public async Task ScdRejectsANulInALaterEntryBeforeWritingAnyBytes(string formatId)
    {
        IFileWriter plugin = formatId == "legacy-scd" ? new LegacyScdPlugin() : new LegacyScdBinaryPlugin();
        using var files = new LegacyScdTestFiles();
        CatalogRecord[] records =
        [
            new("valid", "valid.txt", CatalogRecordKind.File) { Size = 4 },
            new("invalid", "bad\0name.txt", CatalogRecordKind.File) { Size = 4 }
        ];

        var exception = await Assert.ThrowsAnyAsync<IOException>(() => plugin.WriteAsync(files.Output, records.ToAsyncEnumerable()));

        Assert.Contains("NUL character", exception.Message);
        if (File.Exists(files.Output))
        {
            Assert.Equal(0, new FileInfo(files.Output).Length);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReportsLossesForTheWrittenRows(bool binary)
    {
        IFileWriter writer = binary ? new LegacyScdBinaryPlugin() : new LegacyScdPlugin();
        using var files = new LegacyScdTestFiles();
        CatalogRecord[] records =
        [
            new("folder", "Archive", CatalogRecordKind.Folder) { Size = 24 },
            new("file-a", "photo.jpg", CatalogRecordKind.File) { ParentId = "folder", Size = 1234567890 },
            new("file-b", "PHOTO.jpg", CatalogRecordKind.File) { ParentId = "folder", Size = 24 }
        ];
        var bytes = await writer.WriteAsync(files.Output, records.ToAsyncEnumerable());
        Assert.Equal(new FileInfo(files.Output).Length, bytes);

        var losses = await writer.AssessDataLossAsync("part.scd", records.ToAsyncEnumerable());
        Assert.Contains(losses, item => item.Name == FileFormatDataLossFields.LegacyDirectorySizes && item.AffectedCount == 1);
        Assert.Contains(losses, item => item.Name == FileFormatDataLossFields.SizePrecision && item.AffectedCount == 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AssessmentReportsOnlyMissingParentsWithoutSavedPaths(bool binary, bool omitParent)
    {
        IFileWriter writer = binary ? new LegacyScdBinaryPlugin() : new LegacyScdPlugin();
        CatalogRecord[] records =
        [
            new("folder", "Archive", CatalogRecordKind.Folder),
            new("linked", "linked.txt", CatalogRecordKind.File) { ParentId = "folder" },
            new("selected", "selected.txt", CatalogRecordKind.File)
            {
                ParentId = omitParent ? "outside" : null
            },
            new("with-path", "known.txt", CatalogRecordKind.File)
            {
                ParentId = "outside",
                Path = "/Archive/known.txt"
            },
            new("network", "https://example.test/known.txt", CatalogRecordKind.NetworkResource)
            {
                ParentId = "outside"
            }
        ];

        var losses = await writer.AssessDataLossAsync("selection.scd", records.ToAsyncEnumerable());
        var hierarchy = losses.Where(item => item.Name == FileFormatDataLossFields.ParentId);
        if (omitParent)
        {
            Assert.Equal(1, Assert.Single(hierarchy).AffectedCount);
        }
        else
        {
            Assert.Empty(hierarchy);
        }
    }

    [Fact]
    public async Task ReadAsync_ProducesIndependentRootsAndParentLinks()
    {
        using var files = new LegacyScdTestFiles();
        var source = files.WriteSource(System.Text.Encoding.UTF8.GetBytes(
            "Library\\[12 Bytes] x.txt\nLIbrary\\[24 Bytes] x.txt\nhttps://example.test/a\n"));

        var records = await ReadRecordsAsync(source);

        var first = Assert.Single(records, item => item.Name == "Library");
        var second = Assert.Single(records, item => item.Name == "LIbrary");
        var host = Assert.Single(records, item => item.Kind == CatalogRecordKind.NetworkFolder);
        Assert.Null(first.ParentId);
        Assert.Null(second.ParentId);
        Assert.Null(host.ParentId);
        Assert.Contains(records, item => item.Name == "x.txt" && item.ParentId == first.Id && item.Size == 12);
        Assert.Contains(records, item => item.Name == "x.txt" && item.ParentId == second.Id && item.Size == 24);
        Assert.Contains(records, item => item.Kind == CatalogRecordKind.NetworkResource && item.ParentId == host.Id);
        Assert.DoesNotContain(records, item => item.Id == "library");
    }

    [Theory]
    [InlineData("# Photos")]
    [InlineData("  # Photos")]
    public async Task WriteAsync_RejectsCommentPathsBeforeWriting(string name)
    {
        var plugin = new LegacyScdPlugin();
        using var files = new LegacyScdTestFiles();
        var target = files.Output;
        CatalogRecord[] records =
        [
            new("1", "Photos", CatalogRecordKind.Folder),
            new("2", name, CatalogRecordKind.Folder)
        ];
        var result = await Assert.ThrowsAnyAsync<IOException>(() => plugin.WriteAsync(target, records.ToAsyncEnumerable()));

        Assert.Contains(name, result.Message);
        Assert.Contains("read as a comment", result.Message);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task WriteAsync_ObservesCancellationWhileReadingRecords()
    {
        using var files = new LegacyScdTestFiles();
        using var cancellation = new CancellationTokenSource();
        var records = new[] { new CatalogRecord("1", "Photos", CatalogRecordKind.Folder) };

        var cancelled = records.ToAsyncEnumerable().Select(record =>
        {
            cancellation.Cancel();
            return record;
        });
        var plugin = new LegacyScdPlugin();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            plugin.WriteAsync(files.Output, cancelled, cancellationToken: cancellation.Token));
        Assert.False(File.Exists(files.Output));
    }

    [Theory]
    [InlineData("https://example.test/Folder/File.txt", "https://example.test/Folder/File.txt")]
    [InlineData(null, @"https:\\example.test\Folder\File.txt")]
    public async Task WriteAsync_UsesHostAncestryForDetachedRecords(string? detachedPath, string expectedPath)
    {
        using var files = new LegacyScdTestFiles();
        var record = new CatalogRecord("file", "File.txt", CatalogRecordKind.File)
        {
            ParentId = "not-in-output",
            Path = "/https://example.test/Folder/File.txt",
            Size = 24,
            Properties = new Dictionary<string, object?> { [KnownPropertyKeys.FullName] = detachedPath }
        };
        var length = await new LegacyScdPlugin().WriteAsync(files.Output, new[] { record }.ToAsyncEnumerable());

        Assert.Equal(new FileInfo(files.Output).Length, length);
        var decoded = Assert.Single(await ReadRecordsAsync(files.Output), entry => entry.Kind == CatalogRecordKind.File || entry.Kind == CatalogRecordKind.NetworkResource);
        Assert.Equal(expectedPath, decoded.Path);
        Assert.Equal(24, decoded.Size);
    }

    [Fact]
    public async Task DetachedRecordWithCapturedAncestorsKeepsItsHttpsPath()
    {
        using var files = new LegacyScdTestFiles();
        var plugin = new LegacyScdPlugin();
        var record = new CatalogRecord("file", "File.txt", CatalogRecordKind.File)
        {
            Size = 24,
            SourceAncestors =
            [
                new("https://example.test", CatalogRecordKind.NetworkFolder, IsRoot: true),
                new("Folder", CatalogRecordKind.Folder, IsRoot: false)
            ]
        };

        var assessment = await plugin.AssessDataLossAsync(files.Output,
            new[] { record with { ParentId = "omitted" } }.ToAsyncEnumerable());
        Assert.DoesNotContain(assessment, item => item.Name == FileFormatDataLossFields.ParentId);

        await plugin.WriteAsync(files.Output, new[] { record }.ToAsyncEnumerable());
        var decoded = Assert.Single(await ReadRecordsAsync(files.Output),
            entry => entry.Kind == CatalogRecordKind.NetworkResource);
        Assert.Equal("https://example.test/Folder/File.txt", decoded.Path);
    }

    [Fact]
    public async Task AssessDataLossAsync_ReportsSizePrecision()
    {
        IFileWriter[] plugins = [new LegacyScdPlugin(), new LegacyScdBinaryPlugin()];
        CatalogRecord[] records =
        [
            new("large", "large.dat", CatalogRecordKind.File) { Size = 1234567890 },
            new("exact", "exact.dat", CatalogRecordKind.File) { Size = 1200 },
            new("folder", "Folder", CatalogRecordKind.Folder) { Size = 1234567890 }
        ];

        foreach (var plugin in plugins)
        {
            var assessment = await plugin.AssessDataLossAsync("catalog.scd", records.ToAsyncEnumerable());
            var loss = Assert.Single(assessment, item => item.Name == FileFormatDataLossFields.SizePrecision);
            Assert.Equal(1, loss.AffectedCount);
            Assert.Contains("large.dat: 1234567890 bytes", loss.Sample);

        }
    }

    [Fact]
    public async Task ReadAsync_ParsesOwnedScdFixture()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "catalog-sample.scd");

        var catalog = await ReadRecordsAsync(fixturePath);
        Assert.Equal(9, catalog.Count);
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Games\Doom.exe");
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Pictures" && entry.Kind == CatalogRecordKind.Folder);
    }

    [Fact]
    public async Task ReadAsync_ParsesPathWithSquareBrackets()
    {

        // Create test content with a path that contains square brackets
        var testContent = @"[1MB] [Disk]\Games\Doom.exe
[512KB] [Disk]\Music\Song [Remix].mp3
[Disk]\Software [2023]
[2GB] [Disk]\Backup\Archive [2022-12-31].zip
";

        // Read the test content
        using var files = new LegacyScdTestFiles();
        var source = files.WriteSource(System.Text.Encoding.UTF8.GetBytes(testContent));
        var catalog = await ReadRecordsAsync(source);
        Assert.Equal(8, catalog.Count);

        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Games\Doom.exe" && entry.Size == 1048576);
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Music\Song [Remix].mp3" && entry.Size == 524288);
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Software [2023]" && entry.Kind == CatalogRecordKind.Folder);
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Backup\Archive [2022-12-31].zip" && entry.Size == 2147483648);
    }

    [Fact]
    public async Task ReadAsync_ParsesLegacyScdSample()
    {
        var samplePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "gamez.scd");

        if (!File.Exists(samplePath))
        {
            Assert.Fail("Historical SCD fixture is missing.");
        }

        var payload = await ReadRecordsAsync(samplePath);
        Assert.NotEmpty(payload);
        var file = Assert.Single(payload, item => item.Path == @"[Gamez]\Jill of the Jungle episodes 1-3 [Epic Megagames][1992].rar");
        Assert.Equal(466080, file.Size);
    }

    [Fact]
    public async Task WriteAsync_RoundTripsCatalog()
    {
        var plugin = new LegacyScdPlugin();
        var catalog = new List<CatalogRecord>();
        catalog.Add(PathRecord(@"[Disk]\Folder\  File.txt", 1200));
        catalog.Add(PathRecord(@"[Disk]\Readme.md"));

        using var files = new LegacyScdTestFiles();
        var outputPath = files.Output;
        await plugin.WriteAsync(outputPath, catalog.ToAsyncEnumerable());

        var parsed = await ReadRecordsAsync(outputPath);
        Assert.Equal(4, parsed.Count);
        var first = Assert.Single(parsed, entry => entry.Path == @"[Disk]\Folder\  File.txt");
        Assert.Equal(1200, first.Size);
        Assert.Contains(parsed, entry => entry.Path == @"[Disk]\Readme.md");
    }

    [Fact]
    public async Task WriteAsync_RoundTripsDeepChildFirstRows()
    {
        const int depth = 68;
        var rows = Enumerable.Range(0, depth).Reverse().Select(index => new CatalogRecord(
            $"id-{index}", $"level-{index}", index == depth - 1 ? CatalogRecordKind.File : CatalogRecordKind.Folder)
        {
            ParentId = index == 0 ? null : $"id-{index - 1}",
            Size = index == depth - 1 ? 10 : 0
        }).ToArray();

        var plugin = new LegacyScdPlugin();
        using var files = new LegacyScdTestFiles();
        var target = files.Output;
        await plugin.WriteAsync(target, rows.ToAsyncEnumerable());

        var catalog = await ReadRecordsAsync(target);
        var leaf = Assert.Single(catalog, entry => entry.Kind == CatalogRecordKind.File);
        Assert.Equal(string.Join('\\', Enumerable.Range(0, depth).Select(index => $"level-{index}")), leaf.Path);
        Assert.Equal(10, leaf.Size);
    }

    [Fact]
    public async Task ReadThenWriteThenReadAsync_RoundTripsFixtureEntries()
    {
        var samplePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "gamez.scd");

        if (!File.Exists(samplePath))
        {
            Assert.Fail("Historical SCD fixture is missing.");
        }

        var parsed = await ReadRecordsAsync(samplePath);
        Assert.NotEmpty(parsed);

        using var files = new LegacyScdTestFiles();
        var serialized = files.Output;
        await new LegacyScdPlugin().WriteAsync(serialized, parsed.ToAsyncEnumerable());

        var reparsed = await ReadRecordsAsync(serialized);
        Assert.Equal(parsed.Count, reparsed.Count);
        for (var i = 0; i < parsed.Count; i++)
        {
            Assert.Equal(parsed[i].Id, reparsed[i].Id);
            Assert.Equal(parsed[i].ParentId, reparsed[i].ParentId);
            Assert.Equal(parsed[i].Kind, reparsed[i].Kind);
            // Legacy output truncates the numeric field to ten characters.
            Assert.InRange(Math.Abs(parsed[i].Size - reparsed[i].Size), 0, 1024);
        }
    }

    [Theory]
    [InlineData("455,15625  KB   ", 466080L)]
    [InlineData("1.5 MB", 1572864L)]
    [InlineData("8 Bits", 1L)]
    [InlineData("0 Bits", 0L)]
    [InlineData("1024 Bytes", 1024L)]
    [InlineData("1 TB", 1099511627776L)]
    public async Task ReadAsync_ParsesFinalSegmentIndependentlyOfCulture(string size, long expected)
    {
        using var files = new LegacyScdTestFiles();
        var source = files.WriteSource(System.Text.Encoding.UTF8.GetBytes($"[Disk]\\Folder [2023]\\[{size}] File [Remix].txt"));
        var result = await ReadRecordsAsync(source);
        var entry = Assert.Single(result, item => item.Kind == CatalogRecordKind.File);
        Assert.Equal(@"[Disk]\Folder [2023]\File [Remix].txt", entry.Path);
        Assert.Equal(expected, entry.Size);
    }

    [Theory]
    [InlineData(0L, "0          Bits ")]
    [InlineData(1024L, "1024       Bytes")]
    [InlineData(1048576L, "1024       KB   ")]
    [InlineData(1200L, "1.171875   KB   ")]
    public async Task WriteAsync_UsesLegacySegmentLayoutAndPadding(long bytes, string token)
    {
        var plugin = new LegacyScdPlugin();
        var catalog = new List<CatalogRecord>();
        catalog.Add(PathRecord(@"[Disk]\Folder\File.txt", bytes));
        using var files = new LegacyScdTestFiles();
        var target = files.Output;
        await plugin.WriteAsync(target, catalog.ToAsyncEnumerable());
        Assert.Equal($"[Disk]\\Folder\\[{token}] File.txt" + Environment.NewLine,
            await File.ReadAllTextAsync(target));
    }
}
