namespace SisoEntityMapper.Core.Checks;

public enum CheckKind
{
    Ok,
    OkCustom,

    /// <summary>No SISO type: the entity is not mapped (allowed: an entity is mapped or not).</summary>
    NotMapped,

    NotInList,
}
