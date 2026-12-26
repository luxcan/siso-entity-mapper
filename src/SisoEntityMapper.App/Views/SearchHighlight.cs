using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Highlights the parts of a cell's text that the sheet's search matched (<see cref="SearchHighlights"/>). The grid
/// carries the search (<see cref="QueryProperty"/>, inherited by every cell); a TextBlock shows its text through
/// <see cref="TextProperty"/> instead of its own Text, so the highlighted runs can be drawn without losing the binding.
/// A cell that shows part of what the search looked in (the own name or the parents of a SISO name) gives the whole
/// (<see cref="SearchedTextProperty"/>) and which end of it the cell shows, and lights up its share of a match.
/// </summary>
public static class SearchHighlight
{
    /// <summary>The search as typed; set on the grid, inherited by its cells. Empty highlights nothing.</summary>
    public static readonly DependencyProperty QueryProperty = DependencyProperty.RegisterAttached(
        "Query", typeof(string), typeof(SearchHighlight),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.Inherits, OnChanged));

    /// <summary>The text a TextBlock shows, with the searched parts highlighted.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(SearchHighlight), new PropertyMetadata(null, OnChanged));

    /// <summary>How the search looks in the text.</summary>
    public static readonly DependencyProperty MatchProperty = DependencyProperty.RegisterAttached(
        "Match", typeof(SearchMatch), typeof(SearchHighlight), new PropertyMetadata(SearchMatch.Text, OnChanged));

    /// <summary>What the search looked in, when the cell shows only its start or end; null when it is the cell's text.</summary>
    public static readonly DependencyProperty SearchedTextProperty = DependencyProperty.RegisterAttached(
        "SearchedText", typeof(string), typeof(SearchHighlight), new PropertyMetadata(null, OnChanged));

    /// <summary>The cell shows the end of <see cref="SearchedTextProperty"/> (an own name), not its start (the parents).</summary>
    public static readonly DependencyProperty ShowsEndProperty = DependencyProperty.RegisterAttached(
        "ShowsEnd", typeof(bool), typeof(SearchHighlight), new PropertyMetadata(false, OnChanged));

    private const string BrushKey = "SearchHighlightBrush";

    public static string GetQuery(DependencyObject element) => (string)element.GetValue(QueryProperty);

    public static void SetQuery(DependencyObject element, string value) => element.SetValue(QueryProperty, value);

    public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);

    public static SearchMatch GetMatch(DependencyObject element) => (SearchMatch)element.GetValue(MatchProperty);

    public static void SetMatch(DependencyObject element, SearchMatch value) => element.SetValue(MatchProperty, value);

    public static string? GetSearchedText(DependencyObject element) => (string?)element.GetValue(SearchedTextProperty);

    public static void SetSearchedText(DependencyObject element, string? value) => element.SetValue(SearchedTextProperty, value);

    public static bool GetShowsEnd(DependencyObject element) => (bool)element.GetValue(ShowsEndProperty);

    public static void SetShowsEnd(DependencyObject element, bool value) => element.SetValue(ShowsEndProperty, value);

    /// <summary>
    /// Makes a generated cell TextBlock highlight the search: its Text binding moves to <see cref="TextProperty"/>.
    /// A TextBlock without a Text binding is left as it is.
    /// </summary>
    public static void Attach(TextBlock block, SearchMatch match)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (BindingOperations.GetBindingBase(block, TextBlock.TextProperty) is not { } binding)
        {
            return;
        }

        BindingOperations.ClearBinding(block, TextBlock.TextProperty);
        SetMatch(block, match);
        block.SetBinding(TextProperty, binding);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // The search reaches every element under the grid; only the TextBlocks that show their text through this draw it,
        // whether it is set on them in code or by a template.
        if (d is TextBlock block && DependencyPropertyHelper.GetValueSource(block, TextProperty).BaseValueSource != BaseValueSource.Default)
        {
            Draw(block);
        }
    }

    private static void Draw(TextBlock block)
    {
        string text = GetText(block) ?? string.Empty;
        IReadOnlyList<(int Start, int Length)> ranges = Matches(block, text);
        if (ranges.Count == 0)
        {
            block.Text = text;
            return;
        }

        block.Inlines.Clear();
        int at = 0;
        foreach ((int start, int length) in ranges)
        {
            if (start > at)
            {
                block.Inlines.Add(new Run(text[at..start]));
            }

            var match = new Run(text.Substring(start, length));
            match.SetResourceReference(TextElement.BackgroundProperty, BrushKey);
            block.Inlines.Add(match);
            at = start + length;
        }

        if (at < text.Length)
        {
            block.Inlines.Add(new Run(text[at..]));
        }
    }

    /// <summary>Where the search matched the text: in the text itself, or its share of a match in what was searched.</summary>
    private static IReadOnlyList<(int Start, int Length)> Matches(TextBlock block, string text)
    {
        string query = GetQuery(block);
        SearchMatch match = GetMatch(block);
        string searched = GetSearchedText(block) ?? text;
        bool showsEnd = GetShowsEnd(block);
        int offset = searched.Length - text.Length;
        if (offset < 0 || !(showsEnd ? searched.EndsWith(text, StringComparison.Ordinal) : searched.StartsWith(text, StringComparison.Ordinal)))
        {
            searched = text; // the cell is not part of it (yet, while the bindings update): the cell's own text
            offset = 0;
        }

        IReadOnlyList<(int Start, int Length)> ranges = match switch
        {
            SearchMatch.Code => SearchHighlights.InCode(searched, query),
            SearchMatch.SisoName => SearchHighlights.InSisoName(searched, query),
            SearchMatch.Whole => SearchHighlights.InWhole(searched, query),
            _ => SearchHighlights.InText(searched, query),
        };
        return SearchHighlights.Within(ranges, showsEnd ? offset : 0, text.Length);
    }
}
