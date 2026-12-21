using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Collections.ObjectModel;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Reading;
using SkyCD.SDK.FileFormats.Writing;

using SkyCD.Plugin.FileFormat.LegacySkyCD.Export;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Services;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD;

public sealed class LegacyScdPlugin : IFileReaderCapability, IFileWriterCapability
{
    public LegacyScdPlugin(ITranslationService? registry = null)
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

    /// <summary>Version of the desktop final-row size projection supported by this writer.</summary>
    public int LegacyFinalSizeProjectionVersion => 1;

    public async Task<FileFormatDataLossCollection> AssessDataLossAsync(string fileName,
        ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var loss = await LegacyTextCatalogService.AssessTextDataLossAsync(SupportedFormat.FormatId, fileName, catalog.Items.GetAll(cancellationToken), cancellationToken);
        loss.Add(FileFormatDataLossCategories.CatalogMetadata, catalog.Properties.Count);
        return loss;
    }

    public async Task ReadAsync(string sourcePath, ICatalog catalog, CancellationToken cancellationToken = default)
    {
        await catalog.Items.ReplaceAsync(ReadRecordsAsync(sourcePath, cancellationToken), cancellationToken);
    }

    private static async IAsyncEnumerable<CatalogItem> ReadRecordsAsync(string sourcePath,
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

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.GetAll(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var entries = await LegacyTextCatalogService.PrepareWriteAsync(records, rejectNullCharacters: true,
            cancellationToken);

        await using var destination = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        await LegacyCatalogWriter.WriteAllAsync(destination, entries, cancellationToken);
        return destination.Length;
    }
}
