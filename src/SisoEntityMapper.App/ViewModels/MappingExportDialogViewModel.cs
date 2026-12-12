using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The Export Mapping dialog: one system's mapping file (each entity and the one SISO entity type it maps to, or none),
/// as CSV or Excel, optionally with SISO Name and without unmapped entities. Export is off while an entity's SISO type
/// is not in the SISO Entity List.
/// </summary>
public sealed partial class MappingExportDialogViewModel : ObservableObject
{
    public const int PreviewRowCount = 5;

    private readonly Workbook _workbook;

    public MappingExportDialogViewModel(Workbook workbook, SimulationSystem system)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(system);
        _workbook = workbook;
        Systems = workbook.Systems;
        IncludeUnmapped = true;
        SelectedSystem = Systems.FirstOrDefault(s => s.Id == system.Id) ?? system;
    }

    public IReadOnlyList<SimulationSystem> Systems { get; }

    [ObservableProperty]
    public partial SimulationSystem SelectedSystem { get; set; }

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
    public partial bool IncludeSisoName { get; set; }

    [ObservableProperty]
    public partial bool IncludeUnmapped { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> PreviewHeaders { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<IReadOnlyList<string>> PreviewRows { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems))]
    public partial bool CanExport { get; private set; }

    public bool HasProblems => !CanExport;

    /// <summary>Why the file cannot be written yet, with the entities to fix; empty when it can.</summary>
    [ObservableProperty]
    public partial string ProblemText { get; private set; } = string.Empty;

    public TableFileFormat Format => IsExcel ? TableFileFormat.Xlsx : TableFileFormat.Csv;

    public MappingFileExport BuildExport() => MappingFileExporter.Export(_workbook, SelectedSystem.Id, IncludeSisoName, IncludeUnmapped);

    partial void OnSelectedSystemChanged(SimulationSystem value) => Update();

    partial void OnIncludeSisoNameChanged(bool value) => Update();

    partial void OnIncludeUnmappedChanged(bool value) => Update();

    private void Update()
    {
        if (SelectedSystem is null)
        {
            return;
        }

        MappingFileExport export = BuildExport();
        CanExport = export.CanExport;
        PreviewHeaders = export.Table.Headers;
        PreviewRows = export.Table.Rows.Take(PreviewRowCount).Select(r => (IReadOnlyList<string>)r.Select(c => c.Text).ToList()).ToList();
        if (export.CanExport)
        {
            ProblemText = string.Empty;
            return;
        }

        string summary = export.Problems.Count == 1
            ? Strings.MappingExportProblemOne
            : string.Format(CultureInfo.CurrentCulture, Strings.MappingExportProblemMany, export.Problems.Count);
        ProblemText = summary + Environment.NewLine + string.Join(Environment.NewLine, export.Problems);
    }
}
