using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Collections.ObjectModel;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Exceptions;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Export;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD;

public sealed class LegacyScdPlugin : IFileReader, IFileWriter
{
    public LegacyScdPlugin()
    {
    }

    public LegacyScdPlugin(ITranslationRegistry registry) : this()
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(LegacyScdPlugin).Assembly,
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

    public async Task<IReadOnlyList<FileFormatDataLossItem>> AssessDataLossAsync(string fileName,
        IAsyncEnumerable<CatalogRecord> records,
        CancellationToken cancellationToken = default)
    {
        var request = await LegacyTextDataLoss.BuildRequestAsync(SupportedFormat.FormatId, fileName, records,
            cancellationToken);
        var assessment = LegacyTextDataLoss.Assess(request, textFormat: true);
        return assessment.Items;
    }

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
        if (Encoding.ASCII.GetString(signature).Equals("# SkyCD File", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var entry in LegacyScdBinaryReader.Read(source, cancellationToken).Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return ToRecord(entry.Path, entry.SizeBytes, entry.IsDirectory);
            }

            yield break;
        }

        using var reader = new StreamReader(source, Encoding.UTF8, leaveOpen: true);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (LegacyCatalogLine.IsIgnored(line))
            {
                continue;
            }

            if (line.Contains('\0'))
            {
                throw new InvalidLegacyScdBinaryException("unrecognized binary header");
            }

            var parsed = LegacyCatalogLine.ParseTextRecord(line.Trim());
            yield return ToRecord(parsed.Path, parsed.SizeBytes, parsed.IsDirectory);
        }
    }

    private static CatalogRecord ToRecord(string path, long? sizeBytes, bool isDirectory) =>
        new(string.Empty, string.Empty, isDirectory ? CatalogRecordKind.Folder : CatalogRecordKind.File)
        {
            Path = path,
            Size = sizeBytes.GetValueOrDefault()
        };

    public async Task<long> WriteAsync(string destinationPath, IAsyncEnumerable<CatalogRecord> records,
        IReadOnlyDictionary<string, object?>? metadata = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var catalog = await LegacyRowPaths.BuildCatalogAsync(records, textFormat: true, cancellationToken);
        var entries = catalog.Entries.Select(entry => (entry.Path, entry.SizeBytes)).ToArray();
        LegacyCatalogLine.ValidateForWrite(entries, cancellationToken, rejectNullCharacters: true);

        await using var destination = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, bufferSize: 4096, useAsync: true);
        await LegacyCatalogWriter.WriteAllAsync(destination, entries, cancellationToken);
        return destination.Length;
    }
}
