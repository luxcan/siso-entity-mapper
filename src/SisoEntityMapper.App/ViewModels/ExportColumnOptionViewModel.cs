using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>A tick box in the Export dialog for one column; Entity Name is always included.</summary>
public sealed partial class ExportColumnOptionViewModel : ObservableObject
{
    private readonly Action _changed;

    internal ExportColumnOptionViewModel(EntityExportColumn column, bool isChecked, Action changed)
    {
        Column = column;
        _changed = changed;
        IsChecked = IsAlways || isChecked;
    }

    public EntityExportColumn Column { get; }

    public string Label => Column.Header;

    /// <summary>Entity Name: ticked and cannot be unticked.</summary>
    public bool IsAlways => Column.Kind == EntityExportColumnKind.EntityName;

    public bool CanChange => !IsAlways;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    partial void OnIsCheckedChanged(bool value)
    {
        if (IsAlways && !value)
        {
            IsChecked = true;
            return;
        }

        _changed();
    }
}
