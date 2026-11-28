using CircuitEditor.Core.Code;
using CircuitEditor.Infrastructure.Repositories;

namespace CircuitEditor.Tests;

public sealed class ApiCatalogPackageTests
{
    private static readonly IReadOnlyList<ApiPackage> Packages = new EmbeddedApiCatalogRepository().Load();

    [Fact]
    public void AvrPackagesContainPinnedSourcesAndValidDeclarations()
    {
        var required = new Dictionary<string, string>
        {
            ["arduino-avr"] = "1.8.8",
            ["avr-libc"] = "2.0.0 (Arduino AVR GCC 7.3.0-atmel3.6.1-arduino7)",
            ["servo"] = "1.3.0",
            ["stepper"] = "1.1.3",
            ["liquidcrystal"] = "1.0.7",
            ["sd"] = "1.3.0",
            ["ethernet"] = "2.0.2"
        };
        foreach (var (id, version) in required)
        {
            var package = Assert.Single(Packages, item => item.Id == id);
            Assert.Equal(version, package.Source.Version);
            Assert.Equal(ApiPackage.CurrentSchemaVersion, package.SchemaVersion);
            Assert.Matches("^[a-f0-9]{64}$", package.Source.Sha256);
            Assert.NotEmpty(package.Entries);
            Assert.Equal(package.Entries.Count, package.Entries.Select(entry => entry.Id).Distinct().Count());
            Assert.All(package.Entries, entry =>
            {
                Assert.NotEmpty(entry.Name);
                Assert.NotEmpty(entry.Boards);
                Assert.All(entry.Boards, board => Assert.Contains(board, new[] { BoardKind.Uno, BoardKind.Nano }));
                Assert.True(Uri.TryCreate(entry.DocumentationUrl, UriKind.Absolute, out var uri)
                    && uri.Scheme == Uri.UriSchemeHttps);
                if (entry.Kind is ApiEntryKind.Function or ApiEntryKind.Method)
                    Assert.NotEmpty(entry.Overloads!);
            });
        }
    }

    [Fact]
    public void NanoAnalogPinsAndRegisterKindsReflectThePhysicalBoard()
    {
        var core = Packages.Single(package => package.Id == "arduino-avr").Entries;
        Assert.Equal(new[] { BoardKind.Nano }, Assert.Single(core, item => item.Name == "A7").Boards);
        var avr = Packages.Single(package => package.Id == "avr-libc").Entries;
        Assert.Contains(avr, item => item.Name == "PORTB" && item.Kind == ApiEntryKind.Register);
        Assert.Contains(avr, item => item.Name == "ISR" && item.Declaration!.StartsWith("ISR(", StringComparison.Ordinal));
        Assert.Contains(avr, item => item.Name == "PROGMEM" && item.Kind == ApiEntryKind.Macro);
    }

    [Fact]
    public void CallableEntriesPreserveParameterNamesOverloadsAndDefaults()
    {
        var data = Packages.SelectMany(package => package.Entries).ToArray();
        var digitalWrite = Assert.Single(data, entry => entry.Name == "digitalWrite" && entry.Boards.Contains(BoardKind.Uno));
        Assert.Collection(Assert.Single(digitalWrite.Overloads!).Parameters,
            pin => Assert.Equal(new ApiParameter("uint8_t", "pin"), pin),
            level => Assert.Equal(new ApiParameter("uint8_t", "val"), level));
        Assert.Contains(data.Where(entry => entry.Owner == "Stepper"), entry => entry.Name == "Stepper"
            && entry.Overloads!.Count >= 2);
        Assert.Contains(data.Where(entry => entry.Owner == "Print" && entry.Name == "print"),
            entry => entry.Overloads!.Any(overload => overload.Parameters.Any(parameter => parameter.DefaultValue == "DEC")));
    }

    [Fact]
    public void Esp32PackagePreservesDevKitApisAndVersionDifferences()
    {
        var package = Assert.Single(Packages, item => item.Id == "arduino-esp32");
        Assert.Equal("4.0.0", package.Source.Version);
        var adc = Assert.Single(package.Entries, entry => entry.Name == "analogReadMilliVolts");
        Assert.Equal("int32_t", Assert.Single(adc.Overloads!).ReturnType);
        Assert.Contains("uint32_t", adc.VersionNotes);
        Assert.Contains(package.Entries, entry => entry.Owner == "WiFiSTAClass" && entry.Name == "begin");
        Assert.Contains(package.Entries, entry => entry.Owner == "Preferences" && entry.Name == "putString");
        Assert.Contains(package.Entries, entry => entry.Name == "getLocalTime");
        Assert.Contains(package.Entries, entry => entry.Name == "ledcAttach");
        Assert.DoesNotContain(package.Entries, entry => entry.Name == "Serial3");
    }
}
