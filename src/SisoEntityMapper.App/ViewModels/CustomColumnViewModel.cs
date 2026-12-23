using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One custom column in the Custom Columns panel; it belongs to that system only.</summary>
public sealed partial class CustomColumnViewModel : ObservableObject
{
    private readonly SystemSheetViewModel _sheet;

    internal CustomColumnViewModel(SystemSheetViewModel sheet, CustomColumnDefinition definition)
    {
        _sheet = sheet;
        Definition = definition;
    }

    public static IReadOnlyList<CustomColumnType> Types { get; } = [CustomColumnType.Text, CustomColumnType.Number];

    public CustomColumnDefinition Definition { get; }

    public long Id => Definition.Id;

    public string Name
    {
        get => Definition.Name;
        set => _sheet.RenameColumn(this, value);
    }

    public string Unit
    {
        get => Definition.Unit;
        set => _sheet.SetColumnUnit(this, value);
    }

    public CustomColumnType Type
    {
        get => Definition.Type;
        set => _sheet.SetColumnType(this, value);
    }

    public bool IsNumber => Definition.Type == CustomColumnType.Number;

    public string HeaderText => Definition.HeaderText;

    [RelayCommand]
    private void Remove() => _sheet.RemoveColumn(this);

    /// <summary>Re-reads every property (after a change, or to undo a rejected one).</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}
