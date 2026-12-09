namespace SisoEntityMapper.App.ViewModels;

public enum MappingRowKind
{
    /// <summary>A grey section header row.</summary>
    Section,

    /// <summary>A SISO type used by at least one system.</summary>
    Type,

    /// <summary>A fallback rule.</summary>
    Rule,

    /// <summary>The add-row placeholder after the user started typing a pattern.</summary>
    Pending,
}
