using System;
using System.Collections.Generic;
using System.Threading;
using SkyCD.Plugin.FileFormat.LegacySkyCD.Parsing;
using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Capabilities.Provisioning;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD;

/// <summary>Exposes the legacy text line grammar to dependent plugins.</summary>
[NamedService(ParseService, nameof(ParseTextLine), typeof(Func<string, ValueTuple<string, long?, bool>?>))]
[NamedService(ValidateService, nameof(ValidateForWrite),
    typeof(Action<IEnumerable<ValueTuple<string, long?>>, CancellationToken>))]
[NamedService(FormatService, nameof(Format), typeof(Func<string, long?, string>))]
public sealed class LegacyCatalogLineCodec : IPluginCapability
{
    public const string ParseService = "legacy-catalog-line.parse";
    public const string ValidateService = "legacy-catalog-line.validate";
    public const string FormatService = "legacy-catalog-line.format";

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
