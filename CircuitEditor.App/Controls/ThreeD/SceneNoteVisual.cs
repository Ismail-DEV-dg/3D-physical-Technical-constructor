using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Scene;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed class SceneNoteVisual : ModelVisual3D
{
    private (string Text, double FontSize, double WidthScale, string Color)? appearance;
    private readonly TranslateTransform3D position = new();

    internal SceneNoteVisual() => Transform = position;

    internal void Update(MockupNote note, ScenePoint origin)
    {
        position.OffsetX = origin.X;
        position.OffsetY = -origin.Y;
        position.OffsetZ = origin.Z;
        var style = (note.Text, note.FontSize, note.WidthScale, note.Color);
        if (appearance == style) return;
        appearance = style;

        var area = NoteDrawing.Bounds(note);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
            NoteDrawing.Draw(dc, note, 0, 0);
        var plane = new MeshGeometry3D
        {
            Positions = new([new(area.Left, -area.Top, 0), new(area.Left, -area.Bottom, 0),
                new(area.Right, -area.Bottom, 0), new(area.Right, -area.Top, 0)]),
            TriangleIndices = new([0, 1, 2, 0, 2, 3]),
            TextureCoordinates = new([new Point(0, 0), new Point(0, 1), new Point(1, 1), new Point(1, 0)])
        };
        plane.Freeze();
        Content = SceneMeshes.Model(plane, SceneTextureRasterizer.Create(drawing, area, 14, unlit: true));
    }
}
