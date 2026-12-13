using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace SisoEntityMapper.App.Views;

/// <summary>A text column the sheet's search looks in: its cells highlight the parts the search matched (<see cref="SearchHighlight"/>).</summary>
public sealed class SearchTextColumn : DataGridTextColumn
{
    /// <summary>How the search looks in the column's text.</summary>
    public SearchMatch Match { get; set; }

    /// <summary>
    /// What the search looked in, when the column shows only its start or end (e.g. the whole SISO name, of which the
    /// column shows the parents); null when it is the column's own text.
    /// </summary>
    public BindingBase? SearchedBinding { get; set; }

    /// <summary>The column shows the end of what <see cref="SearchedBinding"/> gives (an own name), not its start.</summary>
    public bool ShowsEnd { get; set; }

    protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
    {
        var block = (TextBlock)base.GenerateElement(cell, dataItem);
        if (SearchedBinding is not null)
        {
            block.SetBinding(SearchHighlight.SearchedTextProperty, SearchedBinding);
            SearchHighlight.SetShowsEnd(block, ShowsEnd);
        }

        SearchHighlight.Attach(block, Match);
        return block;
    }
}
