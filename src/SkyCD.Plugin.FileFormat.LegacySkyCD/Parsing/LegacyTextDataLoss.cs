using SkyCD.SDK.Database.Catalog.Properties;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using SkyCD.Plugin.FileFormat.LegacySkyCD.Models;
using SkyCD.SDK.FileFormats.DataLoss;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;

internal static class LegacyTextDataLoss
{
    // Perform field loss counting while reading the source and keep only the path and hierarchy
    // fields needed for the format-specific path reconstruction and collision analysis.
    internal static async Task<(FileFormatDataLossCollection Loss, List<CatalogItem> Paths)> AssessAsync(
        IAsyncEnumerable<CatalogItem> records, string formatId, bool preservesMediaKind, CancellationToken cancellationToken)
    {
        formatId = formatId.ToLowerInvariant();
        var loss = new FileFormatDataLossCollection();
        var paths = new List<CatalogItem>();
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            loss.Add(FileFormatDataLossCategories.EntryIds);
            if (!string.IsNullOrWhiteSpace(record.Status)) loss.Add(FileFormatDataLossCategories.EntryStatuses);
            var propertyCount = record.Properties.LongCount(pair => pair.Value is not null &&
                (pair.Key != KnownPropertyKeys.FullName || LegacyRowPaths.GetSourceHttpsPath(pair.Value) is null));
            if (propertyCount > 0) loss.Add(FileFormatDataLossCategories.EntryProperties, propertyCount);
            if (LosesName(record, formatId)) loss.Add(LegacyLossReasons.ReservedPathSyntax);
            if (LegacyRowPaths.IsNetworkKind(record.Kind.ToString())) loss.Add(LegacyLossReasons.NetworkKinds);
            if (!preservesMediaKind && record.Kind == CatalogItemKind.Media) loss.Add(FileFormatDataLossCategories.EntryKinds);

            var sourceName = record.Properties.GetValueOrDefault(KnownPropertyKeys.FullName);
            var pathProperties = new PropertiesCollection();
            if (sourceName is not null) pathProperties[KnownPropertyKeys.FullName] = sourceName;
            paths.Add(record with { Properties = pathProperties });
        }
        return (loss, paths);
    }

    internal static void AddWrittenLosses(FileFormatDataLossCollection items, IReadOnlyList<CatalogItem> records,
        string formatId, bool textFormat, CancellationToken cancellationToken)
    {
        var ids = records.Select(record => record.Id).ToHashSet(StringComparer.Ordinal);
        var detached = records.Count(record => !string.IsNullOrWhiteSpace(record.ParentId) &&
            !ids.Contains(record.ParentId) && string.IsNullOrWhiteSpace(record.Path) &&
            LegacyRowPaths.GetSourceHttpsPath(record.Properties.GetValueOrDefault(KnownPropertyKeys.FullName)) is null &&
            (!LegacyRowPaths.IsNetworkKind(record.Kind.ToString()) ||
                LegacyRowPaths.GetSourceHttpsPath(record.Name) is null));
        if (detached > 0)
        {
            items.Add(FileFormatDataLossCategories.EntryParentIds, detached);
        }

        var projected = LegacyRowPaths.Build(records, textFormat);
        var collisions = new LegacyPathCaseCollisions();
        collisions.AddPart(projected, formatId, cancellationToken);
        items.AddRange(collisions.CreateLossItems());
        var sizeNames = new LegacySizeNameLoss();
        sizeNames.AddPart(projected, formatId, cancellationToken);
        sizeNames.AddLoss(items);

        long directorySizes = 0;
        long precisionSizes = 0;
        foreach (var row in projected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = records[row.SourceIndex];
            if (row.IsDirectory && source.Size > 0)
            {
                directorySizes++;
            }

            if (row.SizeBytes is not >= 0)
            {
                continue;
            }

            var size = LegacyScdSize.Format(row.SizeBytes.Value);
            if (!LegacyScdSize.TryParse(size, out var restoredBytes) || restoredBytes != source.Size)
            {
                precisionSizes++;
            }
        }

        if (directorySizes > 0) items.Add(LegacyLossReasons.DirectorySizes, directorySizes);
        if (precisionSizes > 0) items.Add(LegacyLossReasons.SizePrecision, precisionSizes);
    }

    private static bool LosesName(CatalogItem entry, string formatId)
    {
        var name = entry.Name.AsSpan();
        if ((formatId is "legacy-scd" or "legacy-scd-binary") && name.Contains('\0'))
        {
            // The SCD writers reject these paths instead of attempting a lossy write.
            return false;
        }

        if (name.ContainsAny("/\\") || name.Trim().Length != name.Length)
        {
            return true;
        }

        if (formatId == "legacy-scd-binary")
        {
            // Binary nodes are length-prefixed. A line feed still breaks the size-prefix parser for a file.
            return name.Contains('\n') && entry.Size >= 0 &&
                !LegacyRowPaths.IsDirectoryKind(entry.Kind.ToString());
        }

        return name.ContainsAny("\r\n");
    }

}
