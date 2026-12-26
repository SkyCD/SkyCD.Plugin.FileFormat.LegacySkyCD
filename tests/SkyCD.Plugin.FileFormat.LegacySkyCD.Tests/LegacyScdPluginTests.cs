using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.Testing;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.SDK.Database.Catalog.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.FileFormats.Writing;
using SkyCD.Plugin.FileFormat.LegacySkyCD;
using Xunit;

using static SkyCD.LegacyFormats.Tests.LegacyScdTestFiles;

namespace SkyCD.LegacyFormats.Tests;

public class LegacyScdPluginTests
{
    [Theory]
    [InlineData("legacy-scd")]
    [InlineData("legacy-scd-binary")]
    public async Task ScdRejectsANulInALaterEntryBeforeWritingAnyBytes(string formatId)
    {
        IFileWriterCapability plugin = formatId == "legacy-scd" ? new LegacyScdPlugin() : new LegacyScdBinaryPlugin();
        using var files = new LegacyScdTestFiles();
        CatalogItem[] records =
        [
            new("valid", "valid.txt", CatalogItemKind.File) { Size = 4 },
            new("invalid", "bad\0name.txt", CatalogItemKind.File) { Size = 4 }
        ];

        var exception = await Assert.ThrowsAnyAsync<IOException>(() => plugin.WriteAsync(files.Output, new InMemoryCatalogRepository(records)));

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
        IFileWriterCapability writer = binary ? new LegacyScdBinaryPlugin() : new LegacyScdPlugin();
        using var files = new LegacyScdTestFiles();
        CatalogItem[] records =
        [
            new("folder", "Archive", CatalogItemKind.Folder) { Size = 24 },
            new("file-a", "photo.jpg", CatalogItemKind.File) { ParentId = "folder", Size = 1234567890 },
            new("file-b", "PHOTO.jpg", CatalogItemKind.File) { ParentId = "folder", Size = 24 }
        ];
        var bytes = await writer.WriteAsync(files.Output, new InMemoryCatalogRepository(records));
        Assert.Equal(new FileInfo(files.Output).Length, bytes);

        var losses = await writer.AssessDataLossAsync("part.scd", new InMemoryCatalogRepository(records));
        Assert.Equal(1, losses["plugins.fileformat.legacyskycd.data_loss.directory_sizes"]);
        Assert.Equal(1, losses["plugins.fileformat.legacyskycd.data_loss.size_precision"]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AssessmentReportsOnlyMissingParentsWithoutSavedPaths(bool binary, bool omitParent)
    {
        IFileWriterCapability writer = binary ? new LegacyScdBinaryPlugin() : new LegacyScdPlugin();
        CatalogItem[] records =
        [
            new("folder", "Archive", CatalogItemKind.Folder),
            new("linked", "linked.txt", CatalogItemKind.File) { ParentId = "folder" },
            new("selected", "selected.txt", CatalogItemKind.File)
            {
                ParentId = omitParent ? "outside" : null
            },
            new("with-path", "known.txt", CatalogItemKind.File)
            {
                ParentId = "outside",
                Path = "/Archive/known.txt"
            },
            new("network", "https://example.test/known.txt", CatalogItemKind.NetworkResource)
            {
                ParentId = "outside"
            }
        ];

        var losses = await writer.AssessDataLossAsync("selection.scd", new InMemoryCatalogRepository(records));
        Assert.Equal(omitParent ? 1 : 0, losses.CategoryCounts.GetValueOrDefault(FileFormatDataLossCategories.EntryParentIds));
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
        var host = Assert.Single(records, item => item.Kind == CatalogItemKind.NetworkFolder);
        Assert.Null(first.ParentId);
        Assert.Null(second.ParentId);
        Assert.Null(host.ParentId);
        Assert.Contains(records, item => item.Name == "x.txt" && item.ParentId == first.Id && item.Size == 12);
        Assert.Contains(records, item => item.Name == "x.txt" && item.ParentId == second.Id && item.Size == 24);
        Assert.Contains(records, item => item.Kind == CatalogItemKind.NetworkResource && item.ParentId == host.Id);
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
        CatalogItem[] records =
        [
            new("1", "Photos", CatalogItemKind.Folder),
            new("2", name, CatalogItemKind.Folder)
        ];
        var result = await Assert.ThrowsAnyAsync<IOException>(() => plugin.WriteAsync(target, new InMemoryCatalogRepository(records)));

        Assert.Contains(name, result.Message);
        Assert.Contains("read as a comment", result.Message);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task WriteAsync_ObservesCancellationWhileReadingRecords()
    {
        using var files = new LegacyScdTestFiles();
        using var cancellation = new CancellationTokenSource();
        var records = new[] { new CatalogItem("1", "Photos", CatalogItemKind.Folder) };

        var cancelled = records.ToAsyncEnumerable().Select(record =>
        {
            cancellation.Cancel();
            return record;
        });
        var plugin = new LegacyScdPlugin();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            plugin.WriteAsync(files.Output, new StreamingCatalogRepository(cancelled), cancellationToken: cancellation.Token));
        Assert.False(File.Exists(files.Output));
    }

    [Theory]
    [InlineData("https://example.test/Folder/File.txt", "https://example.test/Folder/File.txt")]
    [InlineData(null, @"https:\\example.test\Folder\File.txt")]
    public async Task WriteAsync_UsesHostAncestryForDetachedRecords(string? detachedPath, string expectedPath)
    {
        using var files = new LegacyScdTestFiles();
        var record = new CatalogItem("file", "File.txt", CatalogItemKind.File)
        {
            ParentId = "not-in-output",
            Path = "/https://example.test/Folder/File.txt",
            Size = 24,
            Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection { [KnownPropertyKeys.FullName] = detachedPath }
        };
        var length = await new LegacyScdPlugin().WriteAsync(files.Output, new InMemoryCatalogRepository(new[] { record }));

        Assert.Equal(new FileInfo(files.Output).Length, length);
        var decoded = Assert.Single(await ReadRecordsAsync(files.Output), entry => entry.Kind == CatalogItemKind.File || entry.Kind == CatalogItemKind.NetworkResource);
        Assert.Equal(expectedPath, decoded.Path);
        Assert.Equal(24, decoded.Size);
    }

    [Theory]
    [InlineData(false, "legacy-scd")]
    [InlineData(false, "legacy-cscd")]
    [InlineData(true, "legacy-scd-binary")]
    public async Task AssessDataLossAsync_ReportsNamesReinterpretedAsSizePrefixes(bool binary, string formatId)
    {
        var records = new[] { new CatalogRecord("file", "[1 Bytes] report", CatalogRecordKind.File) { Size = -1 } };
        var losses = binary
            ? await new LegacyScdBinaryPlugin().AssessDataLossAsync("catalog.scd", records.ToAsyncEnumerable())
            : await new SkyCD.Plugin.FileFormat.LegacySkyCD.Services.LegacyTextCatalogService()
                .AssessDataLossAsync(formatId, "catalog.scd", records.ToAsyncEnumerable(), default);

        Assert.Single(losses, item => item.Name == "Paths changed because names resemble legacy size prefixes");
    }

    [Fact]
    public async Task AssessDataLossAsync_ReportsSizePrecision()
    {
        IFileWriterCapability[] plugins = [new LegacyScdPlugin(), new LegacyScdBinaryPlugin()];
        CatalogItem[] records =
        [
            new("large", "large.dat", CatalogItemKind.File) { Size = 1234567890 },
            new("exact", "exact.dat", CatalogItemKind.File) { Size = 1200 },
            new("folder", "Folder", CatalogItemKind.Folder) { Size = 1234567890 }
        ];

        foreach (var plugin in plugins)
        {
            var assessment = await plugin.AssessDataLossAsync("catalog.scd", new InMemoryCatalogRepository(records));
            Assert.Equal(1, assessment["plugins.fileformat.legacyskycd.data_loss.size_precision"]);

        }
    }

    [Fact]
    public async Task ReadAsync_ParsesOwnedScdFixture()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "catalog-sample.scd");

        var catalog = await ReadRecordsAsync(fixturePath);
        Assert.Equal(9, catalog.Count);
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Games\Doom.exe");
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Pictures" && entry.Kind == CatalogItemKind.Folder);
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
        Assert.Contains(catalog, entry => entry.Path == @"[Disk]\Software [2023]" && entry.Kind == CatalogItemKind.Folder);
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
        var catalog = new List<CatalogItem>();
        catalog.Add(PathRecord(@"[Disk]\Folder\  File.txt", 1200));
        catalog.Add(PathRecord(@"[Disk]\Readme.md"));

        using var files = new LegacyScdTestFiles();
        var outputPath = files.Output;
        await plugin.WriteAsync(outputPath, new InMemoryCatalogRepository(catalog));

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
        var rows = Enumerable.Range(0, depth).Reverse().Select(index => new CatalogItem(
            $"id-{index}", $"level-{index}", index == depth - 1 ? CatalogItemKind.File : CatalogItemKind.Folder)
        {
            ParentId = index == 0 ? null : $"id-{index - 1}",
            Size = index == depth - 1 ? 10 : 0
        }).ToArray();

        var plugin = new LegacyScdPlugin();
        using var files = new LegacyScdTestFiles();
        var target = files.Output;
        await plugin.WriteAsync(target, new InMemoryCatalogRepository(rows));

        var catalog = await ReadRecordsAsync(target);
        var leaf = Assert.Single(catalog, entry => entry.Kind == CatalogItemKind.File);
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
        await new LegacyScdPlugin().WriteAsync(serialized, new InMemoryCatalogRepository(parsed));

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
        var entry = Assert.Single(result, item => item.Kind == CatalogItemKind.File);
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
        var catalog = new List<CatalogItem>();
        catalog.Add(PathRecord(@"[Disk]\Folder\File.txt", bytes));
        using var files = new LegacyScdTestFiles();
        var target = files.Output;
        await plugin.WriteAsync(target, new InMemoryCatalogRepository(catalog));
        Assert.Equal($"[Disk]\\Folder\\[{token}] File.txt" + Environment.NewLine,
            await File.ReadAllTextAsync(target));
    }
}
