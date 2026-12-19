using SkyCD.Testing;
using System;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.LegacySkyCD;
using SkyCD.SDK.Capabilities.Catalog;
using Xunit;

namespace SkyCD.LegacyFormats.Tests;

internal sealed class LegacyScdTestFiles : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("skycd-scd-tests-");

    public string Output => Path.Combine(directory.FullName, "output.scd");

    public string WriteSource(byte[] bytes)
    {
        var path = Path.Combine(directory.FullName, "input.scd");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public static CatalogItem PathRecord(string path, long? size = null) =>
        new(string.Empty, string.Empty, size is null ? CatalogItemKind.Folder : CatalogItemKind.File)
        {
            Path = path,
            Size = size.GetValueOrDefault()
        };

    public static async Task<IReadOnlyList<CatalogItem>> ReadRecordsAsync(string path)
    {
        using var catalog = new InMemoryCatalogRepository();
        await new LegacyScdPlugin().ReadAsync(path, catalog);
        var records = catalog.Items.GetAll();
        var metadata = catalog.Properties;
        var result = await records.ToArrayAsync();
        Assert.Empty(metadata);
        return result;
    }

    public void Dispose() => directory.Delete(recursive: true);
}
