using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using CircuitEditor.Core.Code;
using CommunityToolkit.Mvvm.ComponentModel;
using ICSharpCode.AvalonEdit.CodeCompletion;

namespace CircuitEditor.App.Interaction;

internal sealed class EditorSignatureProvider(ApiEntry entry, IReadOnlyList<ApiOverload> overloads, int argument)
    : ObservableObject, IOverloadProvider
{
    private int selected = FirstApplicable(overloads, argument);
    private int argument = argument;

    public int SelectedIndex
    {
        get => selected;
        set
        {
            if (value < 0 || value >= Count || !SetProperty(ref selected, value))
                return;
            UpdateContent();
        }
    }

    public int Count => overloads.Count;
    public string CurrentIndexText => $"{SelectedIndex + 1} из {Count}";

    public object CurrentHeader
    {
        get
        {
            var overload = overloads[SelectedIndex];
            var block = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 480 };
            var signature = overload.Signature;
            var start = signature.IndexOf('(');
            if (start < 0 || overload.Parameters.Count == 0)
            {
                block.Text = signature;
                return block;
            }
            block.Inlines.Add(new Run(signature[..(start + 1)]));
            for (var i = 0; i < overload.Parameters.Count; i++)
            {
                if (i != 0)
                    block.Inlines.Add(new Run(", "));
                var parameter = overload.Parameters[i];
                var run = new Run(parameter.Type + (parameter.Name.Length == 0 ? "" : " " + parameter.Name) +
                    (parameter.DefaultValue is null ? "" : " = " + parameter.DefaultValue));
                if (i == argument)
                    run.FontWeight = FontWeights.Bold;
                block.Inlines.Add(run);
            }
            block.Inlines.Add(new Run(")"));
            return block;
        }
    }

    public object CurrentContent
    {
        get
        {
            var overload = overloads[SelectedIndex];
            var parameter = argument < overload.Parameters.Count ? overload.Parameters[argument] : null;
            return parameter is null ? entry.Description ?? "" :
                $"{entry.Description}\nПараметр {argument + 1} · {parameter.Name} ({parameter.Type})".Trim();
        }
    }

    internal void UpdateArgument(int value)
    {
        if (argument == value)
            return;
        argument = value;
        if (argument >= overloads[selected].Parameters.Count)
            SelectedIndex = FirstApplicable(overloads, argument);
        UpdateContent();
    }

    private void UpdateContent()
    {
        OnPropertyChanged(nameof(CurrentIndexText));
        OnPropertyChanged(nameof(CurrentHeader));
        OnPropertyChanged(nameof(CurrentContent));
    }

    private static int FirstApplicable(IReadOnlyList<ApiOverload> overloads, int argument)
    {
        for (var i = 0; i < overloads.Count; i++)
        {
            if (overloads[i].Parameters.Count > argument)
                return i;
        }
        return 0;
    }
}
