using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class BreadboardViewModel
{
    private const double NoteEditorRoom = 425;
    private const double NoteEditorHeight = 40;
    private const double WrappedNoteEditorHeight = 76;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNoteModeHighlighted))] private bool isNoteToolActive;
    private MockupNote? editedNote;
    private MockupNote? heldNote;
    private MockupNote? notePreview;
    private LayoutPoint notePress;
    private LayoutPoint noteGrab;
    private double noteX, noteY;
    [ObservableProperty] private string noteText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNoteModeHighlighted))] private bool isEditingNote;
    public bool IsNoteModeHighlighted => IsNoteToolActive || IsEditingNote;
    [ObservableProperty] private bool canDeleteNote;
    [ObservableProperty] private double noteEditorX;
    [ObservableProperty] private double noteEditorY;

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
        if (input.Action == CanvasAction.Cancel)
        {
            CancelNote();
            return false;
        }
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
                if (preview is null) OpenNoteEditor(input, held);
                else
                {
                    ReplaceNote(held, NoteAtPointer(held), "Перемещение подписи");
                    Revision++;
                }
                return true;
            }
        }
        if (!Project.CanEdit || (input.Pan && !input.RightClick) || input.Action != CanvasAction.Down || Project.Wiring.IsWiring) return false;

        var hit = NoteAt(new(CursorX, CursorY));
        if (input.RightClick && hit is null || !IsNoteToolActive && hit is null) return false;
        if (Project.InGesture) return true;

        if (hit is not null && !IsNoteToolActive && !input.RightClick && !input.DoubleClick)
        {
            heldNote = hit;
            notePress = input.GesturePoint;
            noteGrab = new(CursorX - hit.X, CursorY - hit.Y);
        }
        else OpenNoteEditor(input, hit);
        return true;
    }

    internal MockupNote? NoteAt(LayoutPoint point) => Project.Model.MockupNotes.LastOrDefault(note =>
        point.X >= note.X - 1 && point.X <= note.X + Math.Max(5, note.Text.Length * 1.45) + 1 &&
        point.Y >= note.Y - 1 && point.Y <= note.Y + 4);

    private void OpenNoteEditor(CanvasInput input, MockupNote? hit)
    {
        editedNote = hit;
        CanDeleteNote = hit is not null;
        noteX = hit?.X ?? CursorX;
        noteY = hit?.Y ?? CursorY;
        var height = ViewportWidth < NoteEditorRoom ? WrappedNoteEditorHeight : NoteEditorHeight;
        NoteEditorX = Math.Clamp(input.X, 0, Math.Max(0, ViewportWidth - NoteEditorRoom));
        NoteEditorY = Math.Clamp(input.Y, 0, Math.Max(0, ViewportHeight - height));
        NoteText = hit?.Text ?? "";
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

    private MockupNote NoteAtPointer(MockupNote note) => new(CursorX - noteGrab.X, CursorY - noteGrab.Y, note.Text);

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
        ReplaceNote(editedNote, text.Length == 0 ? null : new MockupNote(noteX, noteY, text), "Подпись на макете");
        CancelNote();
    }

    private void ReplaceNote(MockupNote? previous, MockupNote? replacement, string description)
    {
        if (previous == replacement || !Project.BeginGesture(description)) return;
        var notes = Project.Model.MockupNotes.ToList();
        var index = notes.FindIndex(note => ReferenceEquals(note, previous));
        if (index >= 0)
        {
            if (replacement is null) notes.RemoveAt(index);
            else notes[index] = replacement;
        }
        else if (replacement is not null) notes.Add(replacement);
        Project.Model.SetMockupNotes(notes);
        Project.EndGesture();
        Project.Refresh();
    }

    [RelayCommand]
    private void CancelNote()
    {
        IsNoteToolActive = false;
        editedNote = null;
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
