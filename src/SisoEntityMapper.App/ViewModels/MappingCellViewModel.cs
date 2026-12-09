using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.Core.Mapping;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// What one system shows for one row of the SISO Mapping sheet: the Entity Name cell (with its drop-down) and the
/// Entity Type cell. Choosing an entity sets an override (SISO type rows) or the rule's target (fallback rule rows).
/// </summary>
public sealed partial class MappingCellViewModel : ObservableObject
{
    private readonly SisoMappingSheetViewModel _sheet;

    internal MappingCellViewModel(SisoMappingSheetViewModel sheet, MappingRowViewModel row, long systemId, IReadOnlyList<EntityChoice> choices)
    {
        _sheet = sheet;
        Row = row;
        SystemId = systemId;
        Choices = choices;
    }

    public MappingRowViewModel Row { get; }

    public long SystemId { get; }

    public MappingCell? Cell { get; private set; }

    public MappingKind? Kind => Cell?.Kind;

    public string DisplayText => Cell?.DisplayText ?? string.Empty;

    public string EntityTypeText => Cell?.EntityTypeText ?? string.Empty;

    /// <summary>More than one entity of the system has the code and no override chose one (amber).</summary>
    public bool IsCollision => Cell?.IsUnresolvedCollision == true;

    /// <summary>"(Default)" or "(None)" first, then the system's entities in sheet order.</summary>
    public IReadOnlyList<EntityChoice> Choices { get; }

    /// <summary>The override (type rows) or rule target (rule rows); the first choice when there is none.</summary>
    public EntityChoice? SelectedChoice
    {
        get
        {
            long? chosen = Row.Kind == MappingRowKind.Rule || Cell?.Kind == MappingKind.Override ? Cell?.Entity?.Id : null;
            return Choices.FirstOrDefault(c => c.EntityId == chosen) ?? Choices[0];
        }

        set => _sheet.Choose(this, value);
    }

    internal void Update(MappingCell? cell)
    {
        Cell = cell;
        OnPropertyChanged(string.Empty);
    }
}
