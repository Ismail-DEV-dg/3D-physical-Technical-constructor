using System.Windows.Controls;
using CircuitEditor.App.Interaction;

namespace CircuitEditor.Tests;

public sealed class StatusHintTests
{
    [Fact]
    public void NestedControlsReuseDescriptionsWithoutDisplayingTooltipDetails()
    {
        StaRunner.Run(() =>
        {
            var icon = new TextBlock { Text = "▣" };
            var button = new Button { Content = icon, ToolTip = "Открыть палитру\nДополнительные сведения" };
            Assert.Equal("Открыть палитру", StatusHints.FindDescription(icon));
            StatusHints.SetDescription(button, "Выбрать цвет перемычки");
            Assert.Equal("Выбрать цвет перемычки", StatusHints.FindDescription(icon));
            Assert.Equal("Включить или выключить «Сетка»",
                StatusHints.FindDescription(new CheckBox { Content = "Сетка" }));
        });
    }
}
