
using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using System;
using System.Collections.Generic;

using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Text.Encodings;
using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.SDK.FileFormats.Writing;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Export;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD;

/// <summary>Exports SCD catalogs using the VB6 binary layout.</summary>
public sealed class LegacyScdBinaryPlugin : IFileWriterCapability
{
    public LegacyScdBinaryPlugin(SkyCD.SDK.Localization.ITranslationService? registry = null)
    {
        registry?.RegisterCatalog(new SkyCD.SDK.Localization.EmbeddedTranslationCatalog(typeof(LegacyScdBinaryPlugin).Assembly,
            "SkyCD.Plugin.FileFormat.LegacySkyCD.Translations."));
    }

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

    public async Task<FileFormatDataLossCollection> AssessDataLossAsync(string fileName,
        ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var (items, source) = await LegacyTextDataLoss.AssessAsync(catalog.Items.GetAll(cancellationToken),
            SupportedFormat.FormatId, preservesMediaKind: true, cancellationToken);
        LegacyTextDataLoss.AddWrittenLosses(items, source, SupportedFormat.FormatId, textFormat: false, cancellationToken);
        foreach (var entry in LegacyRowPaths.Build(source))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (source[entry.SourceIndex].Kind == CatalogItemKind.Media && !IsMediaRootPath(entry.Path))
                items.Add(FileFormatDataLossCategories.EntryKinds);
        }

        var encoding = LegacyEncoding.Windows1252;
        foreach (var entry in source)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.Equals(entry.Name, encoding.GetString(encoding.GetBytes(entry.Name)), StringComparison.Ordinal))
                items.Add(LegacyLossReasons.BinaryNameEncoding);
        }

        return items;
    }

    private static bool IsMediaRootPath(string path)
    {
        var root = path.TrimEnd('\\');
        return !root.Contains('\\') &&
               ((root.Length == 2 && char.IsLetter(root[0]) && root[1] == ':') ||
                (root.StartsWith('[') && root.EndsWith(']')));
    }
    public async Task<long> WriteAsync(string destinationPath, ICatalog repository,
        CancellationToken cancellationToken = default)
    {
        var records = repository.Items.GetAll(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var catalog = await LegacyRowPaths.BuildCatalogAsync(records, textFormat: false, cancellationToken);
        await using var destination = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        LegacyScdBinaryWriter.Write(destination, catalog, cancellationToken);
        await destination.FlushAsync(cancellationToken);
        return destination.Length;
    }
}
