using System.Windows;
using System.Windows.Controls;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// A small read-only table of an export's first rows, as in the export mockups: a light header row, thin lines
/// between rows, a rounded border, and long values cut off with "…". Column widths follow how long their values are, within limits, so short columns keep their header readable.
/// </summary>
public sealed class TablePreview : Border
{
    public static readonly DependencyProperty HeadersProperty = DependencyProperty.Register(
        nameof(Headers), typeof(IReadOnlyList<string>), typeof(TablePreview), new PropertyMetadata(null, (d, _) => ((TablePreview)d).Build()));

    public static readonly DependencyProperty RowsProperty = DependencyProperty.Register(
        nameof(Rows), typeof(IReadOnlyList<IReadOnlyList<string>>), typeof(TablePreview), new PropertyMetadata(null, (d, _) => ((TablePreview)d).Build()));

    public TablePreview()
    {
        SetResourceReference(BorderBrushProperty, "GridLineBrush");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(4);
        SnapsToDevicePixels = true;
    }

    public IReadOnlyList<string>? Headers
    {
        get => (IReadOnlyList<string>?)GetValue(HeadersProperty);
        set => SetValue(HeadersProperty, value);
    }

    public IReadOnlyList<IReadOnlyList<string>>? Rows
    {
        get => (IReadOnlyList<IReadOnlyList<string>>?)GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    /// <summary>Space around each value (the mapping file's three columns get a little more).</summary>
    public Thickness CellPadding { get; set; } = new(6, 4, 6, 4);

    private void Build()
    {
        IReadOnlyList<string> headers = Headers ?? [];
        IReadOnlyList<IReadOnlyList<string>> rows = Rows ?? [];
        var grid = new Grid();
        for (int c = 0; c < headers.Count; c++)
        {
            int longest = rows.Select(r => c < r.Count ? r[c].Length : 0).Append(headers[c].Length).Max();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Clamp(longest, 12, 26), GridUnitType.Star) });
        }

        for (int r = 0; r <= rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        var header = new Border { CornerRadius = new CornerRadius(3, 3, 0, 0) };
        header.SetResourceReference(BackgroundProperty, "SubtleBrush");
        Grid.SetColumnSpan(header, Math.Max(1, headers.Count));
        grid.Children.Add(header);
        for (int c = 0; c < headers.Count; c++)
        {
            Add(grid, 0, c, headers[c], isHeader: true, hasLine: rows.Count > 0);
        }

        for (int r = 0; r < rows.Count; r++)
        {
            for (int c = 0; c < headers.Count; c++)
            {
                Add(grid, r + 1, c, c < rows[r].Count ? rows[r][c] : string.Empty, isHeader: false, hasLine: r < rows.Count - 1);
            }
        }

        Child = grid;
    }

    private void Add(Grid grid, int row, int column, string text, bool isHeader, bool hasLine)
    {
        var cell = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, hasLine ? 1 : 0),
            Padding = CellPadding,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = isHeader ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = text.Length > 0 ? text : null,
            },
        };
        cell.SetResourceReference(BorderBrushProperty, "GridLineBrush");
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        grid.Children.Add(cell);
    }
}
