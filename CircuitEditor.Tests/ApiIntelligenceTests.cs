using CircuitEditor.Core.Code;
using CircuitEditor.Infrastructure.Repositories;

namespace CircuitEditor.Tests;

public sealed class ApiIntelligenceTests
{
    private readonly ApiIntelligence intelligence = new(new EmbeddedApiCatalogRepository());

    [Fact]
    public void CompletionRanksCamelCaseAndRespectsBoard()
    {
        Assert.Equal("digitalWrite", Search("dW")[0].Entry.Name);
        Assert.DoesNotContain(Search("A7"), item => item.Entry.Name == "A7");
        Assert.Contains(Search("A7", BoardKind.Nano), item => item.Entry.Name == "A7" && item.Available);
        var unavailable = intelligence.GetSuggestions("A7", 2, BoardKind.Uno, new(0, "A7"), includeUnavailable: true);
        Assert.Contains(unavailable, item => item.Entry.Name == "A7" && !item.Available);
    }

    [Fact]
    public void CompletionFindsInheritedMembersAndUsesLocalDeclarations()
    {
        Assert.Contains(Search("Serial.pr"), item => item.Entry.Name == "print" && item.Entry.Owner == "Print");
        var members = Search("void setup() { Servo drive; drive.att");
        Assert.Equal("Servo.h", Assert.Single(members, item => item.Entry.Name == "attach").MissingHeader);
        Assert.Contains(Search("#include <Servo.h>\nServo drive;\ndrive.att"),
            item => item.Entry.Name == "attach" && item.MissingHeader is null);
        Assert.Empty(Search("missingType."));
    }

    [Fact]
    public void SignatureUsesNearestCallAndQuickInfoUsesDeclaredOwner()
    {
        const string text = "Serial.print(map(7, 4, 9, 0, 10), ";
        var context = Assert.IsType<ApiCallContext>(ApiCallContext.At(text, text.Length));
        Assert.Equal(1, context.ArgumentIndex);
        var symbol = intelligence.QuickInfo(text, context.NameOffset, BoardKind.Uno);
        Assert.Equal("Print", symbol?.Entry.Owner);
        Assert.True(symbol?.Entry.Overloads?.Count > 1);
    }

    [Fact]
    public void Esp32MembersAreAvailableOnlyForTheCorrectBoard()
    {
        Assert.Contains(Search("WiFi.be", BoardKind.Esp32), item =>
            item.Entry.Owner == "WiFiSTAClass" && item.Entry.Name == "begin");
        Assert.DoesNotContain(Search("WiFi", BoardKind.Uno), item => item.Entry.Name == "WiFi");
        const string text = "void setup() { ledcAttach(2, 5000, 8); } void loop() {}";
        Assert.Contains(SketchStructure.Check(text, BoardKind.Uno, intelligence),
            item => item.Code == "CODE_API_BOARD");
        Assert.DoesNotContain(SketchStructure.Check(text, BoardKind.Esp32, intelligence),
            item => item.Code == "CODE_API_BOARD");
    }

    [Fact]
    public void FormatterAndDelimiterChecksPreserveMultilineLiterals()
    {
        const string source = "void setup() {\n auto value = R\"(line1\n    line2)\";\n}\nvoid loop() {}";
        var formatted = SketchLayout.Format(source, 2);
        Assert.Contains("\n    line2", formatted);
        Assert.Equal(formatted, SketchLayout.Format(formatted, 2));
        Assert.Empty(SketchStructure.Check(formatted, BoardKind.Uno, intelligence));
        Assert.Contains(SketchStructure.Check("void setup() {", BoardKind.Uno, intelligence),
            problem => problem.Code == "CODE_DELIMITER");
    }

    private IReadOnlyList<ApiSuggestion> Search(string text, BoardKind board = BoardKind.Uno) =>
        intelligence.GetSuggestions(text, text.Length, board, ApiCompletionContext.At(text, text.Length));
}
