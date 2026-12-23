using System.Globalization;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Sheets;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// Ctrl+V, like Excel: the copied block goes in from the top-left selected cell, down the rows shown, across the columns.
/// One value with several cells selected fills them all. Read-only cells are skipped; values the workbook rejects are
/// listed afterwards; everything else is applied and saved once.
/// </summary>
public abstract partial class SheetViewModel
{
    private const int MaxListedPasteErrors = 10;

    /// <summary>The number of columns of the sheet.</summary>
    public abstract int ColumnCount { get; }

    /// <summary>Pastes clipboard text.</summary>
    /// <param name="text">The clipboard text (tab-separated cells, one row per line).</param>
    /// <param name="selection">The selected cells; a null item is the add row.</param>
    public void PasteText(string text, IReadOnlyList<(object? Item, int Column)> selection)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(selection);
        IReadOnlyList<IReadOnlyList<string>> block;
        try
        {
            block = ClipboardTable.Parse(text);
        }
        catch (FormatException ex)
        {
            Host.Dialogs.ShowMessage(Strings.PasteTitle, string.Format(CultureInfo.CurrentCulture, Strings.PasteUnreadable, ex.Message));
            return;
        }

        Paste(block, selection);
    }

    /// <summary>Pastes rows of cell values (see the class summary for the rules).</summary>
    public void Paste(IReadOnlyList<IReadOnlyList<string>> block, IReadOnlyList<(object? Item, int Column)> selection)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(selection);
        if (block.Count == 0)
        {
            return;
        }

        IReadOnlyList<object> rows = RowsInViewOrder();
        var outcome = new PasteOutcome();
        if (block.Count == 1 && block[0].Count == 1 && selection.Count > 1)
        {
            foreach ((object? item, int column) in selection.Where(c => c.Item is not null))
            {
                PasteCell(item!, column, block[0][0], outcome);
            }
        }
        else if (Anchor(rows, selection) is (int firstRow, int firstColumn))
        {
            for (int r = 0; r < block.Count; r++)
            {
                int rejectedBefore = outcome.Errors.Count;
                object? row = firstRow + r < rows.Count ? rows[firstRow + r] : AddRowForPaste(block[r], firstColumn, outcome);
                if (row is null && outcome.Errors.Count > rejectedBefore)
                {
                    continue; // the new row was refused; its error is listed
                }

                // Columns can be in any order, so the name and the type need not be the first two, or side by side.
                (int Name, int Type)? pair = row is null ? null : NameAndTypeColumns(row);
                if (pair is (int name, int type) && Covers(name) && Covers(type))
                {
                    PasteNameAndType(row!, name, block[r][name - firstColumn], block[r][type - firstColumn], outcome);
                }
                else
                {
                    pair = null;
                }

                bool Covers(int column) => column >= firstColumn && column < firstColumn + block[r].Count;

                for (int c = 0; c < block[r].Count; c++)
                {
                    if (pair is { } done && (firstColumn + c == done.Name || firstColumn + c == done.Type))
                    {
                        continue;
                    }

                    if (row is null || firstColumn + c >= ColumnCount)
                    {
                        outcome.Outside++;
                    }
                    else
                    {
                        PasteCell(row, firstColumn + c, block[r][c], outcome);
                    }
                }
            }
        }

        if (outcome.Changed)
        {
            Host.CommitChanges();
            AfterPaste();
            if (CurrentItem is { } current && CurrentColumn >= 0)
            {
                CellValue = CellText(current, CurrentColumn);
            }
        }

        ReportPaste(outcome);
    }

    /// <summary>The data rows as the grid shows them (filters applied), section rows included, the add row excluded.</summary>
    protected abstract IReadOnlyList<object> RowsInViewOrder();

    /// <summary>Whether a pasted value may go into the cell (the same rule as typing into it).</summary>
    protected abstract bool CanPaste(object item, int column);

    /// <summary>Applies one pasted value through the workbook without saving.</summary>
    /// <exception cref="DomainRuleException">The workbook rejects the value; the message says why.</exception>
    /// <exception cref="FormatException">The value is not a valid code or pattern; the message says why.</exception>
    protected abstract void ApplyPastedValue(object item, int column, string value);

    /// <summary>After a paste changed something (it is saved already): refresh the rows, checks and counts.</summary>
    protected abstract void AfterPaste();

    /// <summary>
    /// The columns of a row's name and entity type: a paste that covers both puts them in together (they are checked as
    /// a pair). Null on sheets without that pair.
    /// </summary>
    protected virtual (int Name, int Type)? NameAndTypeColumns(object item) => null;

    /// <summary>Applies a pasted name and entity type together, without saving (see <see cref="NameAndTypeColumns"/>).</summary>
    /// <exception cref="DomainRuleException">The workbook rejects the pair; the message says why.</exception>
    protected virtual void ApplyPastedNameAndType(object item, string name, string entityType) =>
        throw new NotSupportedException("This sheet has no name and entity type pair.");

    private void PasteNameAndType(object item, int column, string name, string entityType, PasteOutcome outcome)
    {
        try
        {
            ApplyPastedNameAndType(item, name, entityType);
            outcome.Pasted += 2;
        }
        catch (Exception ex) when (ex is DomainRuleException or FormatException)
        {
            outcome.Errors.Add(CellLabel(item, column) + ": " + ex.Message);
        }
    }

    /// <summary>A row for pasted values below the last row; null when this sheet does not add rows that way.</summary>
    private protected virtual object? AddRowForPaste(IReadOnlyList<string> values, int firstColumn, PasteOutcome outcome) => null;

    private static (int Row, int Column)? Anchor(IReadOnlyList<object> rows, IReadOnlyList<(object? Item, int Column)> selection)
    {
        if (selection.Count == 0)
        {
            return null;
        }

        var positions = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < rows.Count; i++)
        {
            positions[rows[i]] = i;
        }

        int Position(object? item) => item is not null && positions.TryGetValue(item, out int index) ? index : rows.Count;

        return (selection.Min(c => Position(c.Item)), selection.Min(c => c.Column));
    }

    private void PasteCell(object item, int column, string value, PasteOutcome outcome)
    {
        if (!CanPaste(item, column))
        {
            outcome.ReadOnly++;
            return;
        }

        try
        {
            ApplyPastedValue(item, column, value);
            outcome.Pasted++;
        }
        catch (Exception ex) when (ex is DomainRuleException or FormatException)
        {
            outcome.Errors.Add(CellLabel(item, column) + ": " + ex.Message);
        }
    }

    private string CellLabel(object item, int column) =>
        SheetRowOf(item) is int row ? SheetColumns.CellName(row, ColumnName(column)) : ColumnName(column);

    /// <summary>Silent when everything went in, as in Excel; otherwise says what was left out and why.</summary>
    private void ReportPaste(PasteOutcome outcome)
    {
        if (outcome.Errors.Count == 0 && outcome.ReadOnly == 0 && outcome.Outside == 0)
        {
            return;
        }

        var lines = new List<string> { string.Format(CultureInfo.CurrentCulture, Strings.PasteSummary, CountText.Plural(outcome.Pasted, Strings.CountCell, Strings.CountCells)) };
        if (outcome.Errors.Count > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, CountText.Choose(outcome.Errors.Count, Strings.PasteNotPastedOne, Strings.PasteNotPasted), outcome.Errors.Count)
                + Environment.NewLine + string.Join(Environment.NewLine, outcome.Errors.Take(MaxListedPasteErrors))
                + (outcome.Errors.Count > MaxListedPasteErrors
                    ? Environment.NewLine + string.Format(CultureInfo.CurrentCulture, Strings.AndMore, outcome.Errors.Count - MaxListedPasteErrors)
                    : string.Empty));
        }

        if (outcome.ReadOnly > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, CountText.Choose(outcome.ReadOnly, Strings.PasteReadOnlySkippedOne, Strings.PasteReadOnlySkipped), outcome.ReadOnly));
        }

        if (outcome.Outside > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, CountText.Choose(outcome.Outside, Strings.PasteOutsideOne, Strings.PasteOutside), outcome.Outside));
        }

        Host.Dialogs.ShowMessage(Strings.PasteTitle, string.Join(Environment.NewLine + Environment.NewLine, lines));
    }
}
