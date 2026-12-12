using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>What the details pane's links do: go to a SISO entry or a system's entity, or copy text.</summary>
public interface ISisoTypeNavigator
{
    /// <summary>Opens the SISO Entity List with the entry's row selected.</summary>
    void RevealSisoEntry(SisoEntry entry);

    /// <summary>Opens the system's sheet with the entity's row selected.</summary>
    void RevealEntity(long systemId, long entityId);

    /// <summary>Puts the text on the clipboard; false (after telling the user) when another program holds it.</summary>
    bool CopyText(string text);
}
