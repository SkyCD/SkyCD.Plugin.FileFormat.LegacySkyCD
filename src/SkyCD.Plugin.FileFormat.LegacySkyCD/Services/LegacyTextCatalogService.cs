using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Export;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;
using SkyCD.SDK.Attributes;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Services;

/// <summary>Reads, prepares, writes, and assesses legacy text catalogs for dependent plugins.</summary>
[NamedService(ServiceKey)]
public sealed class LegacyTextCatalogService
{
    /// <summary>The key used by required-plugin consumers to resolve this service.</summary>
    public const string ServiceKey = "legacy-text-catalog";

    /// <summary>Reads catalog records from a text stream owned by the caller.</summary>
    public async Task<IReadOnlyList<CatalogRecord>> ReadAsync(Stream source, CancellationToken cancellationToken)
    {
        var entries = await ReadEntriesAsync(source, rejectNullCharacters: false, cancellationToken);
        return LegacyPathTreeBuilder.Build(entries, cancellationToken);
    }

    /// <summary>Builds and validates the text entries before the caller creates the destination stream.</summary>
    public Task<IReadOnlyList<(string Path, long? SizeBytes)>> PrepareWriteAsync(
        IAsyncEnumerable<CatalogRecord> records, CancellationToken cancellationToken) =>
        PrepareWriteAsync(records, rejectNullCharacters: false, cancellationToken);

    /// <summary>Writes prepared entries to a text stream owned by the caller.</summary>
    public Task WriteAsync(Stream destination, IReadOnlyList<(string Path, long? SizeBytes)> entries,
        CancellationToken cancellationToken) =>
        LegacyCatalogWriter.WriteAllAsync(destination, entries, cancellationToken);

    /// <summary>Reports the losses expected when writing a legacy text catalog.</summary>
    public Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string formatId, string fileName,
        IAsyncEnumerable<CatalogRecord> records, CancellationToken cancellationToken) =>
        AssessTextDataLossAsync(formatId, fileName, records, cancellationToken);

    internal static async Task<List<LegacyCatalogLineEntry>> ReadEntriesAsync(Stream source,
        bool rejectNullCharacters, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(source, Encoding.UTF8, leaveOpen: true);
        var entries = new List<LegacyCatalogLineEntry>();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (LegacyCatalogLine.IsIgnored(line))
            {
                continue;
            }

            if (rejectNullCharacters && line.Contains('\0'))
            {
                throw new LegacyScdUnrecognizedHeaderException();
            }

            entries.Add(LegacyCatalogLine.ParseTextRecord(line.Trim()));
        }

        return entries;
    }

    internal static async Task<IReadOnlyList<(string Path, long? SizeBytes)>> PrepareWriteAsync(
        IAsyncEnumerable<CatalogRecord> records, bool rejectNullCharacters, CancellationToken cancellationToken)
    {
        var catalog = await LegacyRowPaths.BuildCatalogAsync(records, textFormat: true, cancellationToken);
        var entries = catalog.Entries.Select(entry => (entry.Path, entry.SizeBytes)).ToArray();
        LegacyCatalogLine.ValidateForWrite(entries, cancellationToken, rejectNullCharacters);
        return entries;
    }

    internal static async Task<IReadOnlyList<FileFormatDataLossItem>> AssessTextDataLossAsync(string formatId,
        string fileName, IAsyncEnumerable<CatalogRecord> records, CancellationToken cancellationToken)
    {
        var source = await records.ToArrayAsync(cancellationToken);
        var request = await LegacyTextDataLoss.BuildRequestAsync(formatId, fileName, source.ToAsyncEnumerable(), cancellationToken);
        var items = LegacyTextDataLoss.Assess(request, textFormat: true).Items.ToList();
        AddPathLosses(items, source, formatId, cancellationToken);
        return items;
    }

    internal static void AddPathLosses(List<FileFormatDataLossItem> items, IReadOnlyList<CatalogRecord> records,
        string formatId, CancellationToken cancellationToken)
    {
        var collisions = new LegacyPathCaseCollisions();
        collisions.AddPart(records, formatId, cancellationToken);
        items.AddRange(collisions.CreateLossItems());
        var sizeNames = new LegacySizeNameLoss();
        sizeNames.AddPart(records, formatId, cancellationToken);
        if (sizeNames.CreateLossItem() is { } sizeLoss)
        {
            items.Add(sizeLoss);
        }
    }

}
