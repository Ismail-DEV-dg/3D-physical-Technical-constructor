using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Inputs;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Wiring;
using CircuitEditor.Core.Electronics;

namespace CircuitEditor.App.Controls;

internal static class PhysicalPinToolTips
{
    internal static string? Describe(BreadboardViewModel scene, WireEndpoint endpoint, bool detailed)
    {
        if (endpoint.Kind == WireEndpointKind.BreadboardHole)
        {
            if (scene.Board is not { } board || board.Id != endpoint.OwnerId ||
                board.Definition.Holes.FirstOrDefault(hole => hole.Id == endpoint.TerminalId) is not { } hole) return null;
            var isRail = endpoint.TerminalId.Split('/').Length == 2;
            var text = scene.Project.Wiring.DescribeEndpoint(endpoint) + (isRail ? " · шина питания" : " · монтажное отверстие");
            return detailed ? $"{text}\nЭлектрическая группа: {hole.GroupId}" : text;
        }
        if (scene.Project.Components.FirstOrDefault(item => item.Model.Id == endpoint.OwnerId) is not { } part ||
            part.Footprint.Contacts.FirstOrDefault(contact => contact.Id == endpoint.TerminalId) is not { } contact ||
            part.Model.Definition.Pins.FirstOrDefault(pin => pin.Id == contact.ElectricalPinId) is not { } pin) return null;

        if (part.Model.SplitterOutputs is not null)
            return SplitterVoltage(scene, part, contact, pin.Id).Replace("\n", " · ");

        var summary = $"{part.Reference} · {pin.Name} — {PinPurpose(pin)}";
        if (!detailed) return summary;
        if (contact.Id != pin.Name) summary += $"\nФизический контакт: {contact.Id}";
        var functions = pin.Capabilities.Where(type => type != pin.Type).Select(PinPurpose).ToArray();
        if (functions.Length > 0) summary += "\nТакже: " + string.Join(", ", functions);
        return summary;
    }

    private static string PinPurpose(Pin pin) => pin.IsNoConnect ? "не подключён внутри компонента" :
        pin.Id is "RESET" or "EN" ? "сброс / разрешение работы, активный низкий уровень" :
        pin.IsInputOnly && pin.Type == PinType.DigitalIO ? "цифровой вход" : PinPurpose(pin.Type);

    private static string PinPurpose(PinType type) => type switch
    {
        PinType.Ground => "земля (общий провод)",
        PinType.Power => "контакт питания",
        PinType.DigitalIO => "цифровой вход / выход",
        PinType.AnalogIn => "аналоговый вход",
        PinType.PWM => "ШИМ",
        PinType.I2C_SDA => "линия данных I²C",
        PinType.I2C_SCL => "тактирование I²C",
        PinType.SPI => "линия SPI",
        PinType.UART_TX => "передача UART",
        PinType.UART_RX => "приём UART",
        _ => "вывод компонента"
    };

    public static string? Find(BreadboardViewModel scene, double x, double y) => Find(scene, x, y, out _);

    public static string? Find(BreadboardViewModel scene, double x, double y, out bool splitter)
    {
        splitter = false;
        const double contactHitRadiusMm = .9;
        var pitch = scene.Board?.Definition.HolePitch ?? PhysicalSettings.FreeGridMm;
        foreach (var item in scene.Project.Components.Reverse())
        {
            if (!scene.Hit(item, x, y)) continue;
            foreach (var contact in item.Footprint.Contacts)
            {
                var position = ContactGeometry.World(item.Footprint, contact, scene.PlacementOf(item), pitch);
                if (Math.Pow(position.X - x, 2) + Math.Pow(position.Y - y, 2) > contactHitRadiusMm * contactHitRadiusMm) continue;
                var pin = item.Model.Definition.Pins.Single(pin => pin.Id == contact.ElectricalPinId);
                if (item.Model.SplitterOutputs is not null)
                {
                    splitter = true;
                    return SplitterVoltage(scene, item, contact, pin.Id);
                }
                var legend = pin.Id is "RESET" or "EN" ? "\nСброс / разрешение: active-low, низкий уровень удерживает сброс."
                    : pin.IsInputOnly ? "\ninput only: только вход." : "";
                if (pin.IsNoConnect) legend += "\nNC: ножка присутствует, внутреннего электрического соединения нет.";
                if (item.Model.Definition.Id == "rgb-led" && pin.Id == "COM")
                    legend += "\n" + ComponentInputDefinitions.For("rgb-led")[0].Format(item.Model.Inputs.Values[ComponentInput.RgbCommon]);
                return $"{item.Reference} · контакт {contact.Id}\n{pin.Name} · {pin.Type}{legend}";
            }
            return null;
        }
        return null;
    }

    private static string SplitterVoltage(BreadboardViewModel scene, ComponentViewModel item, ContactDefinition contact, string pinId)
    {
        bool Connected(WireEndpoint endpoint) => endpoint.Kind == WireEndpointKind.ComponentContact && endpoint.OwnerId == item.Model.Id;
        var wires = scene.Project.Model.Circuit.Wires.Where(wire => Connected(wire.Start) || Connected(wire.End)).ToArray();
        double? voltage = null;
        if (wires.Length != 0)
        {
            voltage = scene.Simulation is { HasSession: true } simulation
                ? wires.Select(wire => simulation.State.Wires.GetValueOrDefault(wire.Id)?.Voltage).FirstOrDefault(value => value.HasValue)
                : scene.Project.Analysis?.ReadStaticVoltage(new PinReference(item.Model.Id, pinId));
        }
        var value = voltage is { } measured ? QuantityFormatter.Format(measured, "В") : "напряжение не определено";
        return $"{item.Reference} · {contact.Id}\n{value} · общая шина";
    }
}
