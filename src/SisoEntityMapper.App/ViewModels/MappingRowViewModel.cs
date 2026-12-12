using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Mapping;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One row of the SISO Mapping sheet: a section header, a SISO type, a fallback rule or the add-rule row.</summary>
public sealed partial class MappingRowViewModel : ObservableObject
{
    private readonly SisoMappingSheetViewModel _sheet;
    private readonly string _sectionTitle;

    /// <summary>
    /// Never called: it only exists because the WPF grid offers its add row only for item types with a public
    /// parameterless constructor. The sheet view supplies real new rows through the grid's AddingNewItem event.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public MappingRowViewModel()
    {
        throw new NotSupportedException("Rows are created by their sheet.");
    }

    internal MappingRowViewModel(SisoMappingSheetViewModel sheet, MappingRowKind kind, string sectionTitle = "")
    {
        _sheet = sheet;
        Kind = kind;
        _sectionTitle = sectionTitle;
    }

    public MappingRowKind Kind { get; private set; }

    /// <summary>The resolved row (null for sections and the add-rule row).</summary>
    public MappingRow? Source { get; private set; }

    public IReadOnlyList<MappingCellViewModel> Cells { get; internal set; } = [];

    public int? SheetRow { get; internal set; }

    public bool IsSection => Kind == MappingRowKind.Section;

    public bool IsRule => Kind == MappingRowKind.Rule;

    public FallbackRule? Rule => Source?.Rule;

    /// <summary>A SISO type row whose code is a custom entry (blue bold).</summary>
    public bool IsCustom => Source?.IsCustom == true;

    /// <summary>A SISO type row whose code is not in the SISO Entity List.</summary>
    public bool IsUnknown => Kind == MappingRowKind.Type && Source?.Entry is null;

    /// <summary>The code, the rule's pattern, or the section title.</summary>
    public string CodeText
    {
        get => Kind switch
        {
            MappingRowKind.Section => _sectionTitle,
            MappingRowKind.Rule => Rule!.Pattern.ToShortString(),
            MappingRowKind.Type => Source!.Code?.ToString() ?? string.Empty,
            _ => string.Empty,
        };

        set => _sheet.SetPattern(this, value);
    }

    /// <summary>The SISO name, or the rule's description.</summary>
    public string NameText
    {
        get => Kind switch
        {
            MappingRowKind.Rule => Rule!.Description,
            MappingRowKind.Type => Source!.Entry?.Name ?? Strings.NotInSisoEntityList,
            _ => string.Empty,
        };

        set => _sheet.SetDescription(this, value);
    }

    /// <summary>
    /// Whether a SISO type row matches a normalized search (<see cref="SisoSuggestionService.Normalize"/>): its code or
    /// SISO name, as in the SISO Entity List, or what any system shows it as.
    /// </summary>
    internal bool MatchesSearch(string normalizedQuery) =>
        normalizedQuery.Length == 0
        || SisoSuggestionService.Matches(normalizedQuery, CodeText, NameText.ToLowerInvariant())
        || Cells.Any(c => c.DisplayText.Contains(normalizedQuery, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private void Delete() => _sheet.DeleteRule(this);

    internal void Update(MappingRow source)
    {
        Source = source;
        Kind = source.IsRule ? MappingRowKind.Rule : MappingRowKind.Type;
        for (int i = 0; i < Cells.Count; i++)
        {
            Cells[i].Update(source.Cells[i]);
        }

        OnPropertyChanged(string.Empty);
    }

    /// <summary>Re-reads every property (to undo a rejected edit).</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}
