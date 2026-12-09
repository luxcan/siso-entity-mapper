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

    /// <summary>Saves a SISO-REF-010 re-import in one transaction; false (after telling the user) when saving failed.</summary>
    bool CommitSisoImport();

    /// <summary>Runs work off the UI thread behind the busy overlay.</summary>
    Task<T> RunBusyAsync<T>(string text, Func<T> work);
}
