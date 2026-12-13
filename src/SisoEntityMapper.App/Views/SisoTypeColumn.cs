using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// The SISO Entity Type column of a system sheet: monospace text, edited with <see cref="SisoTypeEditor"/>.
/// The edit writes to the row only when the grid commits the cell; Esc (with the popup closed) cancels it.
/// </summary>
public sealed class SisoTypeColumn : DataGridTextColumn
{
    /// <summary>
    /// Derives from the text column for its typing-starts-editing and copy behaviour; the editor is its own. The binding is
    /// two-way only so the grid treats the column as editable: <see cref="CommitCellEdit"/> does the writing.
    /// </summary>
    public SisoTypeColumn()
    {
        Binding = new Binding(nameof(EntityRowViewModel.SisoText)) { Mode = BindingMode.TwoWay };
    }

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var text = new TextBlock { Style = (Style)Application.Current.FindResource("CodeText") };
        text.SetBinding(TextBlock.TextProperty, new Binding(nameof(EntityRowViewModel.SisoText)) { Mode = BindingMode.OneWay });
        SearchHighlight.Attach(text, SearchMatch.Code);
        return text;
    }

    protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) => new SisoTypeEditor();

    protected override object PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
    {
        var editor = (SisoTypeEditor)editingElement;
        editor.BeginEdit(editingEventArgs);
        return editor.Text;
    }

    protected override bool CommitCellEdit(FrameworkElement editingElement)
    {
        ((SisoTypeEditor)editingElement).Commit();
        return true;
    }

    protected override void CancelCellEdit(FrameworkElement editingElement, object uneditedValue) =>
        ((SisoTypeEditor)editingElement).Cancel();
}
