using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The Export dialog of a system sheet: CSV or Excel, all rows or only the rows the filters show, and which columns
/// (kept in the sheet's order; Entity Name always). It previews the first rows and says whether the file can be
/// imported back. The sheet writes the file once the dialog is accepted.
/// </summary>
public sealed partial class ExportDialogViewModel : ObservableObject
{
    public const int PreviewRowCount = 5;

    private readonly Workbook _workbook;
    private readonly long _systemId;
    private readonly IReadOnlyList<NativeEntity> _shown;
    private readonly List<ExportColumnOptionViewModel> _options;
    private bool _updating;

    public ExportDialogViewModel(Workbook workbook, SimulationSystem system, IReadOnlyList<NativeEntity> shownEntities, IReadOnlyList<string>? rememberedColumns)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(shownEntities);
        _updating = true; // the tick boxes report changes while they are made
        _workbook = workbook;
        _systemId = system.Id;
        _shown = shownEntities;

        Title = string.Format(CultureInfo.CurrentCulture, Strings.ExportSystemTitle, system.Name);
        RowsTitle = string.Format(CultureInfo.CurrentCulture, Strings.ExportRowsOf, system.Name);
        AllRowsText = system.Entities.Count == 1
            ? Strings.ExportAllRowsOne
            : string.Format(CultureInfo.CurrentCulture, Strings.ExportAllRowsMany, system.Entities.Count);
        IsFiltered = shownEntities.Count != system.Entities.Count;
        RememberColumns = rememberedColumns is not null;

        IReadOnlyList<EntityExportColumn> columns = EntityExporter.Columns(workbook);
        _options = columns
            .Select(c => new ExportColumnOptionViewModel(c, rememberedColumns?.Contains(c.Header) ?? IsDefault(c), Update))
            .ToList();
        Groups = new[]
            {
                new ExportColumnGroupViewModel(Strings.ExportGroupEntity, Options(EntityExportColumnKind.EntityName, EntityExportColumnKind.EntityType)),
                new ExportColumnGroupViewModel(Strings.ExportGroupCustom, Options(EntityExportColumnKind.Custom)),
                new ExportColumnGroupViewModel(
                    Strings.ExportGroupSiso,
                    Options(EntityExportColumnKind.SisoEntityType, EntityExportColumnKind.SisoName, EntityExportColumnKind.SisoStatus, EntityExportColumnKind.Check)),
            }
            .Where(g => g.Options.Count > 0)
            .ToList();
        _updating = false;
        Update();
    }

    public string Title { get; }

    public string RowsTitle { get; }

    public string AllRowsText { get; }


    /// <summary>A search or filter hides some rows, so "only the rows the filters show" is a real choice.</summary>
    public bool IsFiltered { get; }

    public IReadOnlyList<ExportColumnGroupViewModel> Groups { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsv))]
    public partial bool IsExcel { get; set; }

    /// <summary>The other format chip (two-way, for the radio buttons).</summary>
    public bool IsCsv
    {
        get => !IsExcel;
        set => IsExcel = !value;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AllRows))]
    public partial bool OnlyShownRows { get; set; }

    /// <summary>The other rows choice (two-way, for the radio buttons).</summary>
    public bool AllRows
    {
        get => !OnlyShownRows;
        set => OnlyShownRows = !value;
    }

    [ObservableProperty]
    public partial bool RememberColumns { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> PreviewHeaders { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<IReadOnlyList<string>> PreviewRows { get; private set; } = [];

    /// <summary>The first lines of the CSV file, shown when CSV is chosen.</summary>
    [ObservableProperty]
    public partial string PreviewText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviewTitle { get; private set; } = string.Empty;

    /// <summary>The file has Entity Name, Entity Type and SISO Entity Type, so it can be imported back.</summary>
    [ObservableProperty]
    public partial bool CanImportBack { get; private set; }

    [ObservableProperty]
    public partial string ImportBackText { get; private set; } = string.Empty;

    /// <summary>The ticks are exactly "For re-import" (that quick pick is shown as chosen).</summary>
    [ObservableProperty]
    public partial bool IsForReimportPicked { get; private set; }

    [ObservableProperty]
    public partial bool IsEverythingPicked { get; private set; }

    /// <summary>Only Entity Name is ticked.</summary>
    [ObservableProperty]
    public partial bool IsClearPicked { get; private set; }

    public TableFileFormat Format => IsExcel ? TableFileFormat.Xlsx : TableFileFormat.Csv;

    /// <summary>The ticked columns, in sheet order.</summary>
    public IReadOnlyList<EntityExportColumn> ChosenColumns => _options.Where(o => o.IsChecked).Select(o => o.Column).ToList();

    /// <summary>What gets written: the chosen columns for all rows, or only the rows the filters show.</summary>
    public ExportTable BuildTable() =>
        EntityExporter.Export(_workbook, _systemId, ChosenColumns, OnlyShownRows && IsFiltered ? _shown : null);

    /// <summary>Ticks exactly the columns an import reads (Entity Name, Entity Type, custom columns, SISO Entity Type).</summary>
    [RelayCommand]
    private void ChooseForReimport() => Tick(o => o.Column.IsImported);

    [RelayCommand]
    private void ChooseEverything() => Tick(_ => true);

    /// <summary>Unticks everything but Entity Name.</summary>
    [RelayCommand]
    private void ClearColumns() => Tick(_ => false);

    partial void OnIsExcelChanged(bool value) => Update();

    partial void OnOnlyShownRowsChanged(bool value) => Update();

    private static bool IsDefault(EntityExportColumn column) => column.Kind != EntityExportColumnKind.Check;

    private List<ExportColumnOptionViewModel> Options(params EntityExportColumnKind[] kinds) =>
        _options.Where(o => kinds.Contains(o.Column.Kind)).ToList();

    private void Tick(Func<ExportColumnOptionViewModel, bool> isChecked)
    {
        _updating = true;
        foreach (ExportColumnOptionViewModel option in _options)
        {
            option.IsChecked = isChecked(option);
        }

        _updating = false;
        Update();
    }

    private void Update()
    {
        if (_updating)
        {
            return;
        }

        ExportTable table = BuildTable();
        ExportTable preview = table with { Rows = table.Rows.Take(PreviewRowCount).ToList() };
        PreviewHeaders = preview.Headers;
        PreviewRows = preview.Rows.Select(r => (IReadOnlyList<string>)r.Select(c => c.Text).ToList()).ToList();
        PreviewText = TableFiles.ToCsv(preview);
        PreviewTitle = IsExcel ? Strings.ExportPreviewRows : Strings.ExportPreviewLines;
        IsForReimportPicked = _options.All(o => o.IsChecked == o.Column.IsImported);
        IsEverythingPicked = _options.All(o => o.IsChecked);
        IsClearPicked = _options.All(o => o.IsChecked == o.IsAlways);
        CanImportBack = EntityExporter.CanImport(ChosenColumns);
        ImportBackText = CanImportBack ? Strings.ExportCanImportBack : Strings.ExportCannotImportBack;
    }
}
