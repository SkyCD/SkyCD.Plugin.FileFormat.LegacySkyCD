using SkyCD.SDK.Properties;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Models;
using SkyCD.SDK.Capabilities.FileFormats;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;

internal static class LegacyTextDataLoss
{
    internal static async Task<FileFormatDataLossRequest> BuildRequestAsync(string formatId, string fileName,
        IAsyncEnumerable<CatalogRecord> records,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = new List<FileFormatDataLossEntry>();
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var properties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in record.Properties)
            {
                if (value is not null && (key != KnownPropertyKeys.FullName ||
                    LegacyRowPaths.GetSourceHttpsPath(value) is null))
                {
                    properties.TryAdd(key, GetPropertyText(value));
                }
            }

            entries.Add(new FileFormatDataLossEntry(record.Id, record.ParentId, record.Name, record.Kind.ToString(),
                record.Size, record.Status, properties)
            { ContentsState = record.ContentsState.ToString() });
        }

        return new FileFormatDataLossRequest(formatId, fileName, entries, [],
            CultureInfo.CurrentUICulture.Name);
    }

    private static string? GetPropertyText(object value)
    {
        if (value is JsonElement { ValueKind: JsonValueKind.String } element)
        {
            try
            {
                return element.GetString();
            }
            catch (InvalidOperationException)
            {
                return element.GetRawText();
            }
        }

        return value.ToString();
    }

    internal static FileFormatDataLossAssessment Assess(
        FileFormatDataLossRequest request, bool preservesMediaKind = false)
    {
        var fieldLosses = FileFormatDataLossAssessmentBuilder.AssessEntries(request,
            FileFormatEntryFieldSupport.Kind | FileFormatEntryFieldSupport.Size | FileFormatEntryFieldSupport.ParentId);
        var items = fieldLosses.ToList();
        AddNameLoss(request, items);
        AddLoss(request, items, FileFormatDataLossFields.LegacyNetworkKinds, entry => LegacyRowPaths.IsNetworkKind(entry.Kind));
        if (!preservesMediaKind)
        {
            var mediaEntries = request.Entries
                .Where(entry => string.Equals(entry.Kind, "Media", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            items.AddRange(FileFormatDataLossAssessmentBuilder.AssessEntries(
                request with { Entries = mediaEntries },
                FileFormatEntryFieldSupport.All & ~FileFormatEntryFieldSupport.Kind));
        }
        return new FileFormatDataLossAssessment(items);
    }

    internal static void AddWrittenLosses(List<FileFormatDataLossItem> items, IReadOnlyList<CatalogRecord> records,
        string formatId, bool textFormat, CancellationToken cancellationToken)
    {
        var ids = records.Select(record => record.Id).ToHashSet(StringComparer.Ordinal);
        var detached = records.Count(record => !string.IsNullOrWhiteSpace(record.ParentId) &&
            !ids.Contains(record.ParentId) && string.IsNullOrWhiteSpace(record.Path) &&
            record.SourceAncestors.Count == 0 &&
            LegacyRowPaths.GetSourceHttpsPath(record.Properties.GetValueOrDefault(KnownPropertyKeys.FullName)) is null &&
            (!LegacyRowPaths.IsNetworkKind(record.Kind.ToString()) ||
                LegacyRowPaths.GetSourceHttpsPath(record.Name) is null));
        if (detached > 0)
        {
            items.Add(new(FileFormatDataLossCategories.Entries, FileFormatDataLossFields.ParentId, detached));
        }

        var projected = LegacyRowPaths.Build(records, textFormat);
        var collisions = new LegacyPathCaseCollisions();
        collisions.AddPart(projected, formatId, cancellationToken);
        items.AddRange(collisions.CreateLossItems());
        var sizeNames = new LegacySizeNameLoss();
        sizeNames.AddPart(projected, formatId, cancellationToken);
        if (sizeNames.CreateLossItem() is { } sizeLoss)
        {
            items.Add(sizeLoss);
        }

        var directorySizes = 0;
        var precisionSizes = 0;
        string? directorySample = null;
        string? precisionSample = null;
        foreach (var row in projected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = records[row.SourceIndex];
            if (row.IsDirectory && source.Size > 0)
            {
                directorySizes++;
                directorySample ??= source.Name;
            }

            if (row.SizeBytes is not >= 0)
            {
                continue;
            }

            var size = LegacyScdSize.Format(row.SizeBytes.Value);
            if (!LegacyScdSize.TryParse(size, out var restoredBytes) || restoredBytes != source.Size)
            {
                precisionSizes++;
                precisionSample ??= FormattableString.Invariant($"{source.Name}: {source.Size} bytes → {size.Trim()}");
            }
        }

        if (directorySizes > 0)
        {
            items.Add(new FileFormatDataLossItem(FileFormatDataLossCategories.Entries,
                FileFormatDataLossFields.LegacyDirectorySizes, directorySizes, directorySample));
        }

        if (precisionSizes > 0)
        {
            items.Add(new FileFormatDataLossItem(FileFormatDataLossCategories.Entries,
                FileFormatDataLossFields.SizePrecision, precisionSizes, precisionSample));
        }
    }

    private static void AddLoss(FileFormatDataLossRequest request, List<FileFormatDataLossItem> items,
        string name, Func<FileFormatDataLossEntry, bool> isAffected)
    {
        var affected = request.Entries.Where(isAffected).ToArray();
        if (affected.Length > 0)
        {
            items.Add(new FileFormatDataLossItem(FileFormatDataLossCategories.Entries, name,
                affected.Length, QuoteName(affected[0].Name)));
        }
    }

    private static void AddNameLoss(FileFormatDataLossRequest request, List<FileFormatDataLossItem> items)
    {
        var formatId = request.FormatId.ToLowerInvariant();
        var affected = 0;
        string? sample = null;
        foreach (var entry in request.Entries)
        {
            if (!LosesName(entry, formatId))
            {
                continue;
            }

            affected++;
            sample ??= QuoteName(entry.Name);
        }

        if (affected > 0)
        {
            items.Add(new FileFormatDataLossItem(FileFormatDataLossCategories.Entries,
                FileFormatDataLossFields.LegacyReservedPathSyntax, affected, sample));
        }
    }

    private static bool LosesName(FileFormatDataLossEntry entry, string formatId)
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
                !LegacyRowPaths.IsDirectoryKind(entry.Kind);
        }

        return name.ContainsAny("\r\n");
    }

    private static string QuoteName(string name) =>
        "\"" + name.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal)
            .Replace("\0", "\\0", StringComparison.Ordinal) + "\"";
}
