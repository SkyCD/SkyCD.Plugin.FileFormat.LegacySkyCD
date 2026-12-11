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

    private sealed class RecordingRegistry : ITranslationRegistry
    {
        public EmbeddedTranslationCatalog? Catalog { get; private set; }

        public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;
    }
}
