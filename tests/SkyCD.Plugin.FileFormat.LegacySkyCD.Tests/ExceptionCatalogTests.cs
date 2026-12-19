using SkyCD.Testing;
using SkyCD.SDK.Models;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SkyCD.LegacyFormats.Tests;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Services;
using SkyCD.SDK.Localization;
using Xunit;

namespace SkyCD.Plugin.FileFormat.LegacySkyCD.Tests;

public sealed class ExceptionCatalogTests
{
    [Fact]
    public void CapabilityRegistersEnglishAndLithuanianExceptionCatalogs()
    {
        var registry = new RecordingRegistry();
        _ = new LegacyScdPlugin(registry);

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        Assert.Equivalent(new[] { "en", "lt" }, catalog.GetSupportedCultures());
        Assert.Contains("invalid_legacy_scd_binary_exception:", catalog.GetCatalog("en"));
        Assert.Contains("invalid_legacy_scd_binary_exception:", catalog.GetCatalog("lt"));
        Assert.Contains("legacy_scd_node_field_limit_exception:", catalog.GetCatalog("en"));
        Assert.Contains("legacy_scd_node_field_limit_exception:", catalog.GetCatalog("lt"));
    }

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    public async Task HttpsDotSegmentUsesThePluginExceptionCatalog(string segment)
    {
        var registry = new RecordingRegistry();
        var plugin = new LegacyScdPlugin(registry);
        using var files = new LegacyScdTestFiles();
        CatalogItem[] records =
        [
            new("root", "https://example.test/", CatalogItemKind.NetworkFolder),
            new("entry", segment, CatalogItemKind.File) { ParentId = "root" }
        ];

        var exception = await Assert.ThrowsAnyAsync<Exception>(() =>
            plugin.WriteAsync(files.Output, new InMemoryCatalogRepository(records)));

        var key = ExceptionTranslationKey.FromType(exception.GetType());
        Assert.EndsWith(".legacy_https_dot_segment_exception", key);
        Assert.Equal(segment, Assert.Single(ExceptionTranslationKey.GetArguments(exception)));
        Assert.Contains("legacy_https_dot_segment_exception:", registry.Catalog!.GetCatalog("en"));
        Assert.Contains("legacy_https_dot_segment_exception:", registry.Catalog.GetCatalog("lt"));
        Assert.False(File.Exists(files.Output));
    }

    private sealed class RecordingRegistry : ITranslationService
    {
        public EmbeddedTranslationCatalog? Catalog { get; private set; }

        public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;

        public System.Collections.Generic.IReadOnlyList<SkyCD.SDK.Capabilities.AutoTranslation.ConfiguredAutomaticTranslator>
            ConfiguredAutomaticTranslators => [];

        public System.Threading.Tasks.Task<string> DoAutomaticTranslatationAsync(string serviceId, string text,
            string? langFrom, string langTo, System.Threading.CancellationToken cancellationToken = default)
            => throw new System.NotSupportedException();
    }
}
