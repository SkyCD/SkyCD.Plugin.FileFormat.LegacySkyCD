using System.Collections.Generic;
using System.Threading;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;
using SkyCD.SDK.Capabilities.FileFormats;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD;

/// <summary>Exposes the legacy text line grammar to dependent plugins.</summary>
public sealed class LegacyCatalogLineCodec : ILegacyCatalogLineCodec
{
    /// <inheritdoc />
    public (string Path, long? SizeBytes, bool IsDirectory)? ParseTextLine(string line)
    {
        if (LegacyCatalogLine.IsIgnored(line))
        {
            return null;
        }

        var entry = LegacyCatalogLine.ParseTextRecord(line.Trim());
        return (entry.Path, entry.SizeBytes, entry.IsDirectory);
    }

    /// <inheritdoc />
    public void ValidateForWrite(IEnumerable<(string Path, long? SizeBytes)> entries,
        CancellationToken cancellationToken) =>
        LegacyCatalogLine.ValidateForWrite(entries, cancellationToken);

    /// <inheritdoc />
    public string Format(string path, long? sizeBytes) => LegacyCatalogLine.Format(path, sizeBytes);
}
