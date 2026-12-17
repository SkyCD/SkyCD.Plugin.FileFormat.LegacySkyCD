using SkyCD.Testing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.SDK.Localization;
using SkyCD.Plugin.FileFormat.LegacySkyCD;
using Xunit;
using SkyCD.SDK.Capabilities.Catalog;
using static SkyCD.LegacyFormats.Tests.LegacyScdTestFiles;

namespace SkyCD.LegacyFormats.Tests;

public sealed class LegacyScdBinaryTests
{
    [Theory]
    [InlineData(0L)]
    [InlineData(1024L)]
    public async Task BinaryRoundTrip_PreservesRootFile(long sizeBytes)
    {
        var catalog = new List<CatalogRecord>();
        catalog.Add(PathRecord("Readme.txt", sizeBytes));
        using var files = new LegacyScdTestFiles();
        var stream = files.Output;

        await new LegacyScdBinaryPlugin().WriteAsync(stream, new InMemoryCatalogRepository(catalog));

        var read = await ReadRecordsAsync(stream);
        var entry = Assert.Single(read);
        Assert.Equal("Readme.txt", entry.Path);
        Assert.Equal(sizeBytes, entry.Size);
        Assert.Equal(CatalogRecordKind.File, entry.Kind);
    }

    [Fact]
    public async Task BinaryWriteAsync_ExposesTheNodeFieldByteLimitOnFailure()
    {
        CatalogRecord[] rows = [PathRecord(new string('a', ushort.MaxValue + 1), 0)];
        using var files = new LegacyScdTestFiles();

        var exception = await Assert.ThrowsAnyAsync<IOException>(() =>
            new LegacyScdBinaryPlugin().WriteAsync(files.Output, new InMemoryCatalogRepository(rows)));

        Assert.Equal("legacy_scd_node_field_limit_exception", ExceptionTranslationKey.FromType(exception.GetType()).Split('.')[^1]);
        Assert.Equal((int)ushort.MaxValue,
            Assert.IsType<int>(Assert.Single(ExceptionTranslationKey.GetArguments(exception))));
    }

    [Fact]
    public async Task BinaryRoundTrip_PreservesSiblingFileNamesThatDifferByLeadingSpace()
    {
        CatalogRecord[] rows =
        [
            new("1", "Archive", CatalogRecordKind.Folder),
            new("2", " Cue Sheet.txt", CatalogRecordKind.File) { ParentId = "1", Size = 128 },
            new("3", "Cue Sheet.txt", CatalogRecordKind.File) { ParentId = "1", Size = 1024 }
        ];
        using var files = new LegacyScdTestFiles();
        var stream = files.Output;

        await new LegacyScdBinaryPlugin().WriteAsync(stream, new InMemoryCatalogRepository(rows));

        var entries = await ReadRecordsAsync(stream);
        Assert.Equal(3, entries.Count);
        Assert.Contains(entries, entry => entry.Path == @"Archive\ Cue Sheet.txt" && entry.Size == 128 && entry.Kind == CatalogRecordKind.File);
        Assert.Contains(entries, entry => entry.Path == @"Archive\Cue Sheet.txt" && entry.Size == 1024 && entry.Kind == CatalogRecordKind.File);
    }

    [Fact]
    public async Task BinaryRoundTrip_PreservesSizeLikePrefixOnParentFolders()
    {
        var catalog = new List<CatalogRecord>();
        catalog.Add(PathRecord(@"[12 Bytes] Root\[42 Bytes] Archive\notes.txt", 101));
        catalog.Add(PathRecord(@"[12 Bytes] Root\Empty"));
        using var files = new LegacyScdTestFiles();
        var stream = files.Output;

        await new LegacyScdBinaryPlugin().WriteAsync(stream, new InMemoryCatalogRepository(catalog));

        var entries = await ReadRecordsAsync(stream);
        Assert.Equal(4, entries.Count);
        var root = Assert.Single(entries, entry => entry.Path == "[12 Bytes] Root");
        var archive = Assert.Single(entries, entry => entry.Path == @"[12 Bytes] Root\[42 Bytes] Archive");
        var file = Assert.Single(entries, entry => entry.Path == @"[12 Bytes] Root\[42 Bytes] Archive\notes.txt");
        var empty = Assert.Single(entries, entry => entry.Path == @"[12 Bytes] Root\Empty");
        Assert.All(new[] { root, archive, empty }, entry => Assert.Equal(CatalogRecordKind.Folder, entry.Kind));
        Assert.Equal(CatalogRecordKind.File, file.Kind);
        Assert.Null(root.ParentId);
        Assert.Equal(root.Id, archive.ParentId);
        Assert.Equal(archive.Id, file.ParentId);
        Assert.Equal(root.Id, empty.ParentId);
        Assert.Equal(101L, file.Size);
    }

    [Fact]
    public async Task BinaryWriteAsync_UsesHistoricalLayoutAndIndependentDecoder()
    {
        var catalog = new List<CatalogRecord>();
        catalog.Add(PathRecord(@"[Disk]\Folder\Readme.txt", 1536));
        catalog.Add(PathRecord(@"[Disk]\Empty"));
        using var files = new LegacyScdTestFiles();
        var stream = files.Output;

        var result = await new LegacyScdBinaryPlugin().WriteAsync(stream, new InMemoryCatalogRepository(catalog));

        var bytes = await File.ReadAllBytesAsync(stream);
        Assert.Equal(bytes.LongLength, result);
        Assert.True(bytes.Length > 5519);
        Assert.Equal("# SkyCD File\r\n", System.Text.Encoding.ASCII.GetString(bytes, 0, 14));
        Assert.Equal(4d, BitConverter.ToDouble(bytes, 391));
        var nodes = DecodeHistoricalNodes(bytes);
        Assert.Equal(("", "n0000001", "[Disk]"), nodes[0]);
        Assert.Equal(("n0000001", "n0000002", "Folder"), nodes[1]);
        Assert.Equal(("n0000002", "n0000003", "[1.5        KB   ] Readme.txt"), nodes[2]);
        Assert.Equal(("n0000001", "n0000004", "Empty"), nodes[3]);
    }

    [Fact]
    public async Task Windows1252NameWarningMatchesNamesWrittenToTheFile()
    {
        CatalogRecord[] records =
        [
            new("lt", "Čia.txt", CatalogRecordKind.File) { Size = 24 },
            new("emoji", "Music 🎵.txt", CatalogRecordKind.File) { Size = 24 },
            new("ansi", "Résumé €.txt", CatalogRecordKind.File) { Size = 24 }
        ];
        using var files = new LegacyScdTestFiles();
        var plugin = new LegacyScdBinaryPlugin();

        var losses = await plugin.AssessDataLossAsync(files.Output, new InMemoryCatalogRepository(records));
        var names = Assert.Single(losses, item => item.Name == FileFormatDataLossFields.Windows1252Names);
        Assert.Equal(FileFormatDataLossCategories.Entries, names.Category);
        Assert.Equal(2, names.AffectedCount);
        var samplePrefix = records[0].Name + " → ";
        Assert.StartsWith(samplePrefix, names.Sample);

        await plugin.WriteAsync(files.Output, new InMemoryCatalogRepository(records));
        var paths = (await ReadRecordsAsync(files.Output)).Select(record => record.Path).ToArray();
        Assert.Equal(3, paths.Length);
        Assert.DoesNotContain(records[0].Name, paths);
        Assert.DoesNotContain(records[1].Name, paths);
        Assert.Contains(records[2].Name, paths);
        Assert.Contains(names.Sample![samplePrefix.Length..], paths);
        var textLosses = await new LegacyScdPlugin().AssessDataLossAsync(files.Output, new InMemoryCatalogRepository(records));
        Assert.DoesNotContain(textLosses, item => item.Name == FileFormatDataLossFields.Windows1252Names);
    }

    [Fact]
    public async Task AssessDataLoss_ReportsOnlyMediaWhoseProjectedPathsLoseTheirKind()
    {
        CatalogRecord[] rows =
        [
            new("root-media", "[Disc]", CatalogRecordKind.Media),
            new("folder", "Library", CatalogRecordKind.Folder),
            new("nested-media", "[Nested]", CatalogRecordKind.Media) { ParentId = "folder" },
            new("plain-media", "Plain", CatalogRecordKind.Media)
        ];
        var loss = await new LegacyScdBinaryPlugin().AssessDataLossAsync("catalog.scd", new InMemoryCatalogRepository(rows));
        var kind = Assert.Single(loss, item => item.Name == FileFormatDataLossFields.Kind);
        Assert.Equal(2, kind.AffectedCount);
    }
    private static List<(string Parent, string Key, string Text)> DecodeHistoricalNodes(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, 5519, bytes.Length - 5519);
        var ansi = System.Text.CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        using var reader = new BinaryReader(stream, ansi);
        var nodes = new List<(string Parent, string Key, string Text)>();
        while (stream.Position < stream.Length)
        {
            nodes.Add((Read(), Read(), Read()));
        }

        return nodes;

        string Read() => ansi.GetString(reader.ReadBytes(reader.ReadUInt16()));
    }
    [Theory]
    [InlineData("binary-sample.scd")]
    [InlineData("text-sample.scd")]
    public async Task ReadAsync_PreservesTreeAndSizes(string name)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", name);
        var entries = await ReadRecordsAsync(source);
        Assert.Equal(4, entries.Count);
        var disk = Assert.Single(entries, entry => entry.Path == "[Disk]");
        var folder = Assert.Single(entries, entry => entry.Path == @"[Disk]\Folder [2023]");
        var file = Assert.Single(entries, entry => entry.Path == @"[Disk]\Folder [2023]\Readme.txt");
        var empty = Assert.Single(entries, entry => entry.Path == @"[Disk]\Empty");
        Assert.Equal(CatalogRecordKind.Media, disk.Kind);
        Assert.Null(disk.ParentId);
        Assert.Equal(CatalogRecordKind.Folder, folder.Kind);
        Assert.Equal(disk.Id, folder.ParentId);
        Assert.Equal(folder.Id, file.ParentId);
        Assert.Equal(disk.Id, empty.ParentId);
        Assert.Equal(1536L, file.Size);
        Assert.Equal(CatalogRecordKind.File, file.Kind);
        Assert.Equal(CatalogRecordKind.Folder, empty.Kind);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(5518)]
    [InlineData(5520)]
    [InlineData(5540)]
    public async Task ReadAsync_RejectsTruncatedBinary(int length)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "binary-sample.scd"));
        using var files = new LegacyScdTestFiles();
        var source = files.WriteSource(bytes[..length]);
        var result = await Assert.ThrowsAnyAsync<IOException>(() => ReadRecordsAsync(source));
        Assert.StartsWith("Invalid legacy binary SCD catalog:", result.Message);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1d)]
    [InlineData(1.5d)]
    [InlineData(double.MaxValue)]
    public async Task ReadAsync_RejectsInvalidNodeCount(double count)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "binary-sample.scd"));
        BitConverter.GetBytes(count).CopyTo(bytes, 391);
        using var files = new LegacyScdTestFiles();
        var source = files.WriteSource(bytes);
        var result = await Assert.ThrowsAnyAsync<IOException>(() => ReadRecordsAsync(source));
        Assert.Contains("invalid node count", result.Message);
    }

    [Fact]
    public async Task ReadAsync_RejectsMissingParent()
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "binary-sample.scd"));
        // The first node has an empty parent; the second refers to "root".
        bytes[5537] = (byte)'x';
        using var files = new LegacyScdTestFiles();
        var source = files.WriteSource(bytes);
        await Assert.ThrowsAnyAsync<IOException>(() => ReadRecordsAsync(source));
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("cycle")]
    [InlineData("null")]
    public async Task ReadAsync_RejectsInvalidTrees(string problem)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Scd", "binary-sample.scd"));
        using var stream = new MemoryStream();
        stream.Write(bytes, 0, 5519);
        stream.Position = 391;
        stream.Write(BitConverter.GetBytes(2d));
        stream.Position = 5519;
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.Latin1, leaveOpen: true))
        {
            var rows = problem switch
            {
                "duplicate" => new[] { ("", "root", "[Disk]"), ("root", "root", "Folder") },
                "cycle" => new[] { ("child", "root", "[Disk]"), ("root", "child", "Folder") },
                _ => new[] { ("", "root", "[Disk]"), ("root", "child", "Fol\0der") }
            };
            foreach (var (parent, key, text) in rows)
            {
                foreach (var value in new[] { parent, key, text })
                {
                    var data = System.Text.Encoding.Latin1.GetBytes(value);
                    writer.Write((ushort)data.Length);
                    writer.Write(data);
                }
            }
        }
        using var files = new LegacyScdTestFiles();
        var source = files.WriteSource(stream.ToArray());
        var result = await Assert.ThrowsAnyAsync<IOException>(() => ReadRecordsAsync(source));
        Assert.StartsWith("Invalid legacy binary SCD catalog:", result.Message);
    }
}
