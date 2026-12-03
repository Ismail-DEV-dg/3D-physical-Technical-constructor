using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using CircuitEditor.App.Services;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;

namespace CircuitEditor.App.Controls;

internal static class NoteDrawing
{
    private static readonly ConditionalWeakTable<MockupNote, Tuple<DrawingGroup, Rect>> Cache = new();

    internal static Rect Bounds(MockupNote note) => Cache.GetValue(note, Render).Item2;
    internal static Rect WorldBounds(MockupNote note)
    {
        var area = Bounds(note);
        area.Offset(note.X, note.Y);
        return area;
    }

    internal static Point RightHandle(Rect area) => new(area.Right, area.Top + area.Height / 2);

    internal static bool Contains(MockupNote note, LayoutPoint point) =>
        Bounds(note).Contains(point.X - note.X, point.Y - note.Y);

    internal static void Draw(DrawingContext dc, MockupNote note, double x, double y)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.DrawDrawing(Cache.GetValue(note, Render).Item1);
        dc.Pop();
    }

    private static Tuple<DrawingGroup, Rect> Render(MockupNote note)
    {
        var ink = PhysicalDrawing.Ink(note.Color);
        var text = WpfTextMeasurer.Format(note.Text, note.FontSize, ink);
        var glyphs = text.BuildGeometry(new Point(0, 0));
        var color = ink.Color;
        var outline = .2126 * color.R + .7152 * color.G + .0722 * color.B >= 130 ? Brushes.Black : Brushes.White;
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.PushTransform(new ScaleTransform(note.WidthScale, 1));
            dc.DrawGeometry(null, new Pen(outline, .18) { LineJoin = PenLineJoin.Round }, glyphs);
            dc.DrawGeometry(ink, null, glyphs);
            dc.Pop();
        }
        drawing.Freeze();
        var bounds = new Rect(0, 0, text.WidthIncludingTrailingWhitespace * note.WidthScale, text.Height);
        bounds.Union(drawing.Bounds);
        bounds.Inflate(.4, .4);
        return Tuple.Create(drawing, bounds);
    }
}
