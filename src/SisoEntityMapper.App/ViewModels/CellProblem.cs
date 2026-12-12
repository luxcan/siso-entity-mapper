using SisoEntityMapper.App.Resources;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// Why a typed cell value is not saved, as the card under the cell shows it: a title, the reason, an optional detail
/// line (e.g. the entity that already has the code), and what to do.
/// </summary>
public sealed record CellProblem(string Title, string Reason, string Hint, string Detail = "")
{
    /// <summary>A value refused while editing a cell that already holds one: fix it, or Esc puts the old value back.</summary>
    public static CellProblem ForEdit(string reason) => new(Strings.NotSavedTitle, reason, Strings.EditFixHint);

    public override string ToString() => Reason;
}
