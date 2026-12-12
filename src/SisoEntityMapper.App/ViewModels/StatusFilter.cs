namespace SisoEntityMapper.App.ViewModels;

/// <summary>Whether SISO-REF-010 still stands behind the entry (see <see cref="Core.SisoStatus"/>), on the SISO Entity List sheet.</summary>
public enum StatusFilter
{
    All,
    Current,
    Deprecated,
}
