using SisoEntityMapper.App.Services;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>What a sheet needs from the shell: the open workbook, dialogs, and saving after each committed edit.</summary>
public interface ISheetHost
{
    Workbook Workbook { get; }

    IDialogService Dialogs { get; }

    /// <summary>Saves the user's content and schedules a Problems refresh; false (after telling the user) when saving failed.</summary>
    bool CommitChanges();

    /// <summary>Saves which groups each sheet has open or closed (no Problems refresh); false (after telling the user) when it failed.</summary>
    bool CommitGroupStates();

    /// <summary>Saves a SISO-REF-010 re-import in one transaction; false (after telling the user) when saving failed.</summary>
    bool CommitSisoImport();

    /// <summary>Opens the system's sheet with the entity's row selected.</summary>
    void RevealEntity(long systemId, long entityId);

    /// <summary>Runs work off the UI thread behind the busy overlay.</summary>
    Task<T> RunBusyAsync<T>(string text, Func<T> work);
}
