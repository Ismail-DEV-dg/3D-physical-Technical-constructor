using System.Windows.Media;
using CircuitEditor.Core.Code;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace CircuitEditor.App.Interaction;

internal sealed class EditorBracketRenderer : IBackgroundRenderer, IDisposable
{
    private readonly TextEditor editor;
    private (int Left, int Right)? pair;

    internal EditorBracketRenderer(TextEditor editor)
    {
        this.editor = editor;
        editor.TextArea.TextView.BackgroundRenderers.Add(this);
        editor.TextArea.Caret.PositionChanged += Refresh;
        editor.TextChanged += Refresh;
    }

    public KnownLayer Layer => KnownLayer.Selection;

    private void Refresh(object? sender, EventArgs e)
    {
        pair = SketchLayout.BracketPair(editor.Text, editor.CaretOffset);
        editor.TextArea.TextView.InvalidateLayer(Layer);
    }

    public void Draw(TextView view, DrawingContext drawingContext)
    {
        if (pair is not { } value || !view.VisualLinesValid)
            return;
        var geometry = new BackgroundGeometryBuilder { CornerRadius = 2, AlignToWholePixels = true };
        geometry.AddSegment(view, new TextSegment { StartOffset = value.Left, Length = 1 });
        geometry.AddSegment(view, new TextSegment { StartOffset = value.Right, Length = 1 });
        var outline = new Pen((Brush)editor.FindResource("AccentBrush"), 1);
        drawingContext.DrawGeometry((Brush)editor.FindResource("HoverBrush"), outline, geometry.CreateGeometry());
    }

    public void Dispose()
    {
        editor.TextArea.TextView.BackgroundRenderers.Remove(this);
        editor.TextArea.Caret.PositionChanged -= Refresh;
        editor.TextChanged -= Refresh;
    }
}
