using System.Collections.Generic;
using System.Threading;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;
using SkyCD.SDK.Attributes;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Services;

/// <summary>Exposes the legacy text line grammar to dependent plugins.</summary>
[NamedService(ServiceKey)]
public sealed class LegacyCatalogLineCodec
{
    /// <summary>The key used by required-plugin consumers to resolve this codec.</summary>
    public const string ServiceKey = "legacy-catalog-line";

    public (string Path, long? SizeBytes, bool IsDirectory)? ParseTextLine(string line)
    {
        if (LegacyCatalogLine.IsIgnored(line))
        {
            return null;
        }

        var entry = LegacyCatalogLine.ParseTextRecord(line.Trim());
        return (entry.Path, entry.SizeBytes, entry.IsDirectory);
    }

    public void ValidateForWrite(IEnumerable<(string Path, long? SizeBytes)> entries,
        CancellationToken cancellationToken) =>
        LegacyCatalogLine.ValidateForWrite(entries, cancellationToken);

    public string Format(string path, long? sizeBytes) => LegacyCatalogLine.Format(path, sizeBytes);
}
