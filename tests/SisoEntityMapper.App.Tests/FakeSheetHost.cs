using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.Tests;

/// <summary>An in-memory workbook behind a sheet; counts the saves a real shell would make.</summary>
internal sealed class FakeSheetHost(Workbook workbook) : ISheetHost
{
    public Workbook Workbook { get; } = workbook;

    public FakeDialogService FakeDialogs { get; } = new();

    public IDialogService Dialogs => FakeDialogs;

    public int Commits { get; private set; }

    public int SisoImportCommits { get; private set; }

    public bool CommitChanges()
    {
        Commits++;
        return true;
    }

    public int GroupStateCommits { get; private set; }

    public bool CommitGroupStates()
    {
        GroupStateCommits++;
        return true;
    }

    public bool CommitSisoImport()
    {
        SisoImportCommits++;
        return true;
    }

    public IReadOnlyList<string>? RememberedExportColumns { get; set; }

    public void RememberExportColumns(IReadOnlyList<string>? headers) => RememberedExportColumns = headers;

    public (long SystemId, long EntityId)? RevealedEntity { get; private set; }

    public void RevealEntity(long systemId, long entityId) => RevealedEntity = (systemId, entityId);

    public Task<T> RunBusyAsync<T>(string text, Func<T> work) => Task.FromResult(work());
}
