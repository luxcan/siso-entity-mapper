using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One tab at the bottom of the window: a system sheet or one of the two reference sheets.</summary>
public sealed partial class SheetTabViewModel : ObservableObject
{
    private readonly MainViewModel _owner;

    internal SheetTabViewModel(MainViewModel owner, SheetKind kind, long? systemId, string title)
    {
        _owner = owner;
        Kind = kind;
        SystemId = systemId;
        Title = title;
    }

    public SheetKind Kind { get; }

    public long? SystemId { get; }

    public string Title { get; }

    public bool IsSystem => Kind == SheetKind.System;

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [RelayCommand]
    private void Select() => _owner.SelectTab(this);

    [RelayCommand]
    private void Rename() => _owner.RenameSystem(this);

    [RelayCommand]
    private void Delete() => _owner.DeleteSystem(this);

    [RelayCommand]
    private void MoveLeft() => _owner.MoveSystem(this, _owner.SystemTabs.IndexOf(this) - 1);

    [RelayCommand]
    private void MoveRight() => _owner.MoveSystem(this, _owner.SystemTabs.IndexOf(this) + 1);

    [RelayCommand]
    private void SortAscending() => _owner.SortSystems(descending: false);

    [RelayCommand]
    private void SortDescending() => _owner.SortSystems(descending: true);
}
