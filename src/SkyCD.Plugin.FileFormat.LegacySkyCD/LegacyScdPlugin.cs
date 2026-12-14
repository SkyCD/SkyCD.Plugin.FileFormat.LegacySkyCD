using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Collections.ObjectModel;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Export;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Services;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD;

public sealed class LegacyScdPlugin : IFileReader, IFileWriter
{
    public LegacyScdPlugin(ITranslationRegistry? registry = null)
    {
        registry?.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(LegacyScdPlugin).Assembly,
            "SkyCD.Plugin.FileFormat.LegacySkyCD.Translations."));
    }

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "legacy-scd",
            DisplayName: "SkyCD Legacy Text Format",
            Extensions: [".scd"],
            MimeTypes: ["application/vnd.skycd.scd"],
            CanRead: true,
            CanWrite: true);

    public async Task<FileFormatSizeProjection?> ProjectSizeAsync(string fileName,
        IAsyncEnumerable<CatalogRecord> records, IReadOnlyDictionary<string, object?>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        var entries = await LegacyTextCatalogService.PrepareWriteAsync(records, rejectNullCharacters: true,
            cancellationToken);
        using var output = new CountingWriteStream();
        await LegacyCatalogWriter.WriteAllAsync(output, entries, cancellationToken);
        return new FileFormatSizeProjection(output.Length, IsExact: true);
    }

    public Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        IAsyncEnumerable<CatalogRecord> records, CancellationToken cancellationToken = default) =>
        LegacyTextCatalogService.AssessTextDataLossAsync(SupportedFormat.FormatId, fileName, records, cancellationToken);

    public FileReadResult ReadAsync(string sourcePath, CancellationToken cancellationToken = default) =>
        new(ReadRecordsAsync(sourcePath, cancellationToken), ReadOnlyDictionary<string, object?>.Empty);

    private static async IAsyncEnumerable<CatalogRecord> ReadRecordsAsync(string sourcePath,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var source = File.OpenRead(sourcePath);
        var signature = new byte[(int)Math.Min(source.Length, 12)];
        await source.ReadExactlyAsync(signature, cancellationToken);
        source.Position = 0;
        var paths = new List<LegacyCatalogLineEntry>();
        if (Encoding.ASCII.GetString(signature).Equals("# SkyCD File", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var entry in LegacyScdBinaryReader.Read(source, cancellationToken).Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                paths.Add(new LegacyCatalogLineEntry(entry.Path, entry.SizeBytes, entry.IsDirectory));
            }
        }
        else
        {
            paths = await LegacyTextCatalogService.ReadEntriesAsync(source, rejectNullCharacters: true, cancellationToken);
        }
        foreach (var record in LegacyPathTreeBuilder.Build(paths, cancellationToken))
        {
            yield return record;
        }
    }

    public async Task<long> WriteAsync(string destinationPath, IAsyncEnumerable<CatalogRecord> records,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = await LegacyTextCatalogService.PrepareWriteAsync(records, rejectNullCharacters: true,
            cancellationToken);

        await using var destination = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        await LegacyCatalogWriter.WriteAllAsync(destination, entries, cancellationToken);
        return destination.Length;
    }
}
