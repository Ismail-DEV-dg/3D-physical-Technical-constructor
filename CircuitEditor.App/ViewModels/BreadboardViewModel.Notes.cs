using CircuitEditor.App.Controls;
using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Physical;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class BreadboardViewModel
{
    private const double NoteEditorRoom = 306;
    private const double NoteEditorHeight = 365;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNoteModeHighlighted))] private bool isNoteToolActive;
    private MockupNote? editedNote;
    private MockupNote? heldNote;
    private MockupNote? notePreview;
    private MockupNote? selectedNote;
    private NoteResizeHandle resizeHandle;
    private LayoutPoint notePress;
    private LayoutPoint noteGrab;
    private LayoutPoint noteOrigin;
    private double noteX, noteY;
    [ObservableProperty] private string noteText = "";
    private ColorPaletteViewModel? noteColorPicker;
    public ColorPaletteViewModel NoteColorPicker => noteColorPicker ??=
        new(() => editedNote?.Color ?? MockupNote.DefaultColor, _ => { });
    internal MockupNote? SelectedNote => Project.Model.MockupNotes.FirstOrDefault(note => ReferenceEquals(note, selectedNote));
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNoteModeHighlighted))] private bool isEditingNote;
    public bool IsNoteModeHighlighted => IsNoteToolActive || IsEditingNote;
    [ObservableProperty] private bool canDeleteNote;
    [ObservableProperty] private double noteEditorX;
    [ObservableProperty] private double noteEditorY;

    partial void OnIsEditingNoteChanged(bool value)
    {
        if (!value)
        {
            editedNote = null;
            CanDeleteNote = false;
            NoteColorPicker.IsOpen = false;
        }
    }

    [RelayCommand]
    private void BeginNote()
    {
        if (!Project.CanEdit || Project.InGesture) return;
        SelectTool("Select");
        CancelNote();
        IsNoteToolActive = true;
        Project.StatusMessage = "Щёлкните на макете, чтобы напечатать подпись.";
    }

    private bool RouteNote(CanvasInput input)
    {
        if (heldNote is { } held)
        {
            if (input.Action == CanvasAction.Move)
            {
                if (notePreview is not null || input.ExceedsDragThreshold(notePress))
                    PreviewNote(held);
                return true;
            }
            if (input.Action == CanvasAction.Up)
            {
                var preview = notePreview;
                heldNote = null;
                notePreview = null;
                if (preview is null) return true;
                var changed = NoteAtPointer(held);
                var action = resizeHandle == NoteResizeHandle.None ? "Перемещение подписи" : "Размер подписи";
                if (ReplaceNote(held, changed, action)) selectedNote = changed;
                Revision++;
                return true;
            }
        }
        if (!Project.CanEdit || Project.InGesture || (input.Pan && !input.RightClick) || Project.Wiring.IsWiring) return false;
        if (input.Action is not (CanvasAction.Down or CanvasAction.Up)) return false;
        var point = new LayoutPoint(CursorX, CursorY);
        var handle = input.NoteHandle;
        if (handle == NoteResizeHandle.None && input.NoteTarget is null && !input.RightClick &&
            input.Action == CanvasAction.Down && !IsNoteToolActive)
            handle = NoteHandleAt(point);
        var hit = input.NoteTarget ?? (handle != NoteResizeHandle.None ? SelectedNote : NoteAt(point));
        if (input.RightClick)
        {
            if (hit is null) return false;
            if (input.Action == CanvasAction.Up)
            {
                if (input.Pan) return false;
                OpenNoteEditor(input, hit);
            }
            return true;
        }
        if (IsNoteToolActive)
        {
            if (input.Action == CanvasAction.Up) OpenNoteEditor(input, hit);
            return true;
        }
        if (input.Action != CanvasAction.Down) return false;
        SelectNote(hit);
        if (hit is null) return false;
        if (input.DoubleClick) return true;
        heldNote = hit;
        resizeHandle = handle;
        notePress = input.GesturePoint;
        noteOrigin = point;
        noteGrab = new(CursorX - hit.X, CursorY - hit.Y);
        return true;
    }

    internal MockupNote? NoteAt(LayoutPoint point) => Project.Model.MockupNotes.LastOrDefault(note =>
        NoteDrawing.Contains(note, point));

    internal void SelectNote(MockupNote? note)
    {
        if (ReferenceEquals(selectedNote, note)) return;
        selectedNote = note;
        Revision++;
    }

    internal NoteResizeHandle NoteHandleAt(LayoutPoint point)
    {
        if (SelectedNote is not { } note || IsEditingNote) return NoteResizeHandle.None;
        var area = NoteDrawing.WorldBounds(note);
        var tolerance = PhysicalSettings.ToMillimeters(6 / Zoom);
        if (Math.Abs(point.X - area.Right) > tolerance) return NoteResizeHandle.None;
        var right = NoteDrawing.RightHandle(area);
        return (Math.Abs(point.Y - right.Y), Math.Abs(point.Y - area.Bottom)) switch
        {
            var (middle, bottom) when bottom <= tolerance && bottom <= middle => NoteResizeHandle.Corner,
            var (middle, _) when middle <= tolerance => NoteResizeHandle.Right,
            _ => NoteResizeHandle.None
        };
    }

    private void OpenNoteEditor(CanvasInput input, MockupNote? hit)
    {
        editedNote = hit;
        SelectNote(hit);
        CanDeleteNote = hit is not null;
        noteX = hit?.X ?? CursorX;
        noteY = hit?.Y ?? CursorY;
        NoteEditorX = Math.Clamp(input.X, 0, Math.Max(0, ViewportWidth - NoteEditorRoom));
        NoteEditorY = Math.Clamp(input.Y, 0, Math.Max(0, ViewportHeight - NoteEditorHeight));
        NoteText = hit?.Text ?? "";
        NoteColorPicker.IsOpen = false;
        NoteColorPicker.IsOpen = true;
        IsNoteToolActive = false;
        IsEditingNote = true;
    }

    internal MockupNote DisplayNote(MockupNote note) =>
        ReferenceEquals(note, heldNote) && notePreview is { } preview ? preview : note;

    private void PreviewNote(MockupNote note)
    {
        notePreview = NoteAtPointer(note);
        Revision++;
    }

    private MockupNote NoteAtPointer(MockupNote note)
    {
        if (resizeHandle == NoteResizeHandle.None)
            return new(CursorX - noteGrab.X, CursorY - noteGrab.Y, note.Text, note.FontSize, note.WidthScale, note.Color);
        var area = NoteDrawing.Bounds(note);
        var fontSize = resizeHandle == NoteResizeHandle.Corner
            ? Math.Clamp(note.FontSize * (1 + (CursorY - noteOrigin.Y) / area.Height),
                MockupNote.MinimumFontSize, MockupNote.MaximumFontSize)
            : note.FontSize;
        var widthScale = Math.Clamp(note.WidthScale * (1 + (CursorX - noteOrigin.X) / area.Width) * note.FontSize / fontSize,
            MockupNote.MinimumWidthScale, MockupNote.MaximumWidthScale);
        return new(note.X, note.Y, note.Text, fontSize, widthScale, note.Color);
    }

    [RelayCommand]
    private void SaveNote()
    {
        if (!IsEditingNote || !Project.CanEdit) return;
        var text = NoteText.Replace("\r", "").Replace("\n", " ").Trim();
        if (text.Length > MockupNote.MaximumLength) return;
        if (text.Length == 0 && editedNote is null) { CancelNote(); return; }
        CommitNote(text);
    }

    [RelayCommand]
    private void DeleteNote()
    {
        if (IsEditingNote && editedNote is not null && Project.CanEdit)
            CommitNote("");
    }

    private void CommitNote(string text)
    {
        var note = text.Length == 0 ? null : new MockupNote(noteX, noteY, text,
            editedNote?.FontSize ?? MockupNote.DefaultFontSize, editedNote?.WidthScale ?? 1, NoteColorPicker.DraftColor);
        var replaced = ReplaceNote(editedNote, note, "Подпись на макете");
        CancelNote();
        if (replaced) SelectNote(note);
    }

    private bool ReplaceNote(MockupNote? previous, MockupNote? replacement, string description)
    {
        if (previous == replacement) return false;
        var notes = Project.Model.MockupNotes.ToList();
        var index = notes.FindIndex(note => ReferenceEquals(note, previous));
        if ((previous is not null && index < 0) || !Project.BeginGesture(description)) return false;
        if (index >= 0)
        {
            if (replacement is null) notes.RemoveAt(index);
            else notes[index] = replacement;
        }
        else if (replacement is not null) notes.Add(replacement);
        Project.Model.SetMockupNotes(notes);
        Project.EndGesture();
        Project.Refresh();
        return true;
    }

    [RelayCommand]
    private void CancelNote()
    {
        IsNoteToolActive = false;
        SelectNote(null);
        heldNote = null;
        if (notePreview is not null)
        {
            notePreview = null;
            Revision++;
        }
        CanDeleteNote = false;
        IsEditingNote = false;
    }
}
