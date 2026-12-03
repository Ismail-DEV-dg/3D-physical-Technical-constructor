using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class BreadboardViewModel
{
    [ObservableProperty] private bool isRulerActive;
    internal LayoutPoint? RulerStart { get; private set; }
    internal LayoutPoint? RulerEnd { get; private set; }
    private bool rulerComplete;
    internal bool IsRulerMeasuring => RulerStart is not null && !rulerComplete;
    public string RulerReadout => IsRulerActive && RulerStart is { } start && RulerEnd is { } end
        ? $"Линейка · {Math.Sqrt(Math.Pow(end.X - start.X, 2) + Math.Pow(end.Y - start.Y, 2)):0.##} мм"
        : "";

    [RelayCommand]
    private void ToggleRuler()
    {
        if (Project.InGesture) return;
        var activate = !IsRulerActive;
        SelectTool("Select");
        IsRulerActive = activate;
        Project.StatusMessage = activate ? "Линейка: укажите две точки. Esc — выйти." : "Линейка выключена.";
    }

    private bool RouteRuler(CanvasInput input)
    {
        if (!IsRulerActive || input.Pan || input.Action is not (CanvasAction.Down or CanvasAction.Move)) return false;
        var point = new LayoutPoint(CursorX, CursorY);
        if (input.Action == CanvasAction.Down)
        {
            if (RulerStart is null || rulerComplete)
            {
                RulerStart = point;
                RulerEnd = point;
                rulerComplete = false;
            }
            else
            {
                RulerEnd = point;
                rulerComplete = true;
                Project.StatusMessage = RulerReadout;
            }
        }
        else if (RulerStart is not null && !rulerComplete)
            RulerEnd = point;
        else
            return false;

        OnPropertyChanged(nameof(RulerReadout));
        Revision++;
        return true;
    }

    private void ClearRuler()
    {
        if (!IsRulerActive) return;
        IsRulerActive = false;
        RulerStart = null;
        RulerEnd = null;
        rulerComplete = false;
        OnPropertyChanged(nameof(RulerReadout));
        Revision++;
    }
}
