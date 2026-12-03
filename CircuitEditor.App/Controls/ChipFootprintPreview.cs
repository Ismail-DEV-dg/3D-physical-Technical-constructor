using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Chips;

namespace CircuitEditor.App.Controls;

public sealed class ChipFootprintPreview : FrameworkElement
{
    public static readonly DependencyProperty DefinitionProperty = DependencyProperty.Register(nameof(Definition),
        typeof(ChipDefinition), typeof(ChipFootprintPreview), new FrameworkPropertyMetadata(null,
            FrameworkPropertyMetadataOptions.AffectsRender));

    public ChipDefinition? Definition
    {
        get => (ChipDefinition?)GetValue(DefinitionProperty);
        set => SetValue(DefinitionProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Definition is not { } chip || ChipPackage.PinCount(chip.Package) == 0) return;
        var footprint = ChipPackage.Footprint(chip);
        var bounds = footprint.Body;
        var transform = Projection(bounds);
        if (!transform.HasInverse) return;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        dc.PushTransform(new MatrixTransform(transform));
        ChipPackageDrawing.Draw(dc, footprint, chip.Package.ToString());
        dc.Pop();
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        if (Definition is not { } chip || ChipPackage.PinCount(chip.Package) == 0) return;
        var footprint = ChipPackage.Footprint(chip);
        var transform = Projection(footprint.Body);
        if (!transform.HasInverse) return;
        transform.Invert();
        var at = transform.Transform(args.GetPosition(this));
        var contact = footprint.Contacts.FirstOrDefault(c => Math.Abs(c.Position.X - at.X) < 1.6 &&
            Math.Abs(c.Position.Y - at.Y) < .95);
        StatusHints.Report(this, contact is not null
            ? $"Вывод {contact.Id} · найдите его номер в таблице выводов, чтобы изменить назначение."
            : $"{chip.Package} · предпросмотр корпуса и расположения выводов.");
    }

    protected override void OnMouseLeave(MouseEventArgs args)
    {
        StatusHints.Report(this, null);
        base.OnMouseLeave(args);
    }

    private Matrix Projection(Core.Layout.LayoutRect bounds)
    {
        var scale = Math.Min(Math.Max(0, ActualWidth - 20) / 12, Math.Max(0, ActualHeight - 16) / (bounds.Height + 2));
        return new(scale, 0, 0, scale, ActualWidth / 2 - (bounds.X + bounds.Width / 2) * scale,
            ActualHeight / 2 - (bounds.Y + bounds.Height / 2) * scale);
    }
}
