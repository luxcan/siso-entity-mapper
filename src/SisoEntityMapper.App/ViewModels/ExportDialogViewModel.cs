using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The Export dialog of a system sheet: every entity and every column (Kind, Domain and Category included) in one Excel
/// sheet, whatever the sheet's search and filters show; the only choice is grouped rows or a flat list. The sheet writes
/// the file once the dialog is accepted.
/// </summary>
public sealed partial class ExportDialogViewModel : ObservableObject
{
    private readonly Workbook _workbook;
    private readonly long _systemId;

    public ExportDialogViewModel(Workbook workbook, SimulationSystem system, bool grouped = false)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(system);
        _workbook = workbook;
        _systemId = system.Id;
        GroupRows = grouped;
        Title = string.Format(CultureInfo.CurrentCulture, Strings.ExportSystemTitle, system.Name);
    }

    public string Title { get; }

    /// <summary>
    /// Rows in the grouped sheet's order (Kind › Domain › Category); in an Excel file each group starts with a grey row
    /// that Excel collapses and expands. Starts as the sheet is: on when it is grouped.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FlatList))]
    public partial bool GroupRows { get; set; }

    /// <summary>The other rows choice (two-way, for the radio buttons).</summary>
    public bool FlatList
    {
        get => !GroupRows;
        set => GroupRows = !value;
    }

    /// <summary>What gets written: every entity with every column.</summary>
    public ExportTable BuildTable() => EntityExporter.Export(_workbook, _systemId, EntityExporter.Columns(_workbook.FindSystem(_systemId)!), GroupRows);
}
