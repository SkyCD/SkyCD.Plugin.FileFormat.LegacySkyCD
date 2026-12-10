using System;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Catalog;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.FileFormats;
using SkyCD.Text.Encodings;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Export;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD;

/// <summary>Exports SCD catalogs using the VB6 binary layout.</summary>
public sealed class LegacyScdBinaryPlugin : IFileWriter
{
    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "legacy-scd-binary",
            DisplayName: "SkyCD Legacy Binary Format",
            Extensions: [".scd"],
            MimeTypes: ["application/vnd.skycd.scd"],
            CanRead: false,
            CanWrite: true);

    /// <summary>Version of the desktop final-row size projection supported by this writer.</summary>
    public int LegacyFinalSizeProjectionVersion => 1;

    public async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        IAsyncEnumerable<CatalogRecord> records,
        CancellationToken cancellationToken = default)
    {
        var request = await LegacyTextDataLoss.BuildRequestAsync(SupportedFormat.FormatId, fileName, records,
            cancellationToken);
        var items = LegacyTextDataLoss.Assess(request, preservesMediaKind: true).Items.ToList();
        var encoding = LegacyEncoding.Windows1252;
        var affected = 0;
        string? sample = null;
        foreach (var entry in request.Entries)
        {
            var encodedName = encoding.GetString(encoding.GetBytes(entry.Name));
            if (string.Equals(entry.Name, encodedName, StringComparison.Ordinal))
            {
                continue;
            }

            affected++;
            sample ??= $"{entry.Name} → {encodedName}";
        }

        if (affected > 0)
        {
            items.Add(new FileFormatDataLossItem(FileFormatDataLossCategories.Entries,
                FileFormatDataLossFields.Windows1252Names, affected, sample));
        }

        return items;
    }

    public async Task<long> WriteAsync(string destinationPath, IAsyncEnumerable<CatalogRecord> records,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var catalog = await LegacyRowPaths.BuildCatalogAsync(records, textFormat: false, cancellationToken);
        await using var destination = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        LegacyScdBinaryWriter.Write(destination, catalog, cancellationToken);
        await destination.FlushAsync(cancellationToken);
        return destination.Length;
    }
}
