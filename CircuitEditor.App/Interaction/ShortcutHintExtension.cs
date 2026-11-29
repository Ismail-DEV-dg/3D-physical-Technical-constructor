using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using CircuitEditor.App.Services;
namespace CircuitEditor.App.Interaction;
public sealed class ShortcutHintExtension(string id) : MarkupExtension
{
    public bool KeysOnly { get; set; }
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Application.Current?.TryFindResource("ShortcutSettings") is IShortcutSettings settings
            ? new Binding($"[{id}]") { Source = settings, Mode = BindingMode.OneWay,
                Converter = KeysOnly ? new ShortcutKeysConverter() : null }.ProvideValue(serviceProvider)
            : KeysOnly ? string.Join(" / ", ShortcutCatalog.Bindings.Where(item => item.Id == id).Select(item => item.Keys))
                : ShortcutCatalog.Hint(id);
}
