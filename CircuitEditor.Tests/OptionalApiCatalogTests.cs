using System.IO;
using CircuitEditor.Core.Code;
using CircuitEditor.Infrastructure.Repositories;

namespace CircuitEditor.Tests;

public sealed class OptionalApiCatalogTests
{
    [Fact]
    public void OptionalPacksLoadOnlyFromTheKnownManifestAndPreserveBothLcdVariants()
    {
        var embedded = new EmbeddedApiCatalogRepository().Load();
        var installed = new EmbeddedApiCatalogRepository(PackFolder()).Load();
        Assert.DoesNotContain(embedded, package => package.Id == "esp32-idf");
        Assert.Equal(21, installed.Count - embedded.Count);
        Assert.Contains(installed, package => package.Id == "esp32-idf" &&
            package.Entries.Any(entry => entry.Name == "esp_timer_get_time"));
        Assert.Contains(embedded, package => package.Id == "esp32-freertos" &&
            package.Entries.Any(entry => entry.Name == "xQueueCreate" && entry.Kind == ApiEntryKind.Macro));

        var lcd = installed.Where(package => package.Id.StartsWith("liquidcrystal-i2c-", StringComparison.Ordinal)).ToArray();
        Assert.Equal(new[] { "1.1.2", "2.0.0" }, lcd.Select(package => package.Source.Version).Order().ToArray());
        Assert.All(lcd, package => Assert.Contains(package.Entries, entry => entry.Owner == "LiquidCrystal_I2C" &&
            entry.Name == "init" && entry.Overloads?.Any(overload => overload.Parameters.Count == 0) == true));
    }

    private static string PackFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var folder = Path.Combine(directory.FullName, "tools", "ApiCatalogGenerator", "Packs");
            if (Directory.Exists(folder))
                return folder;
        }
        throw new DirectoryNotFoundException("The API catalog generator's packs are required for this test.");
    }
}
