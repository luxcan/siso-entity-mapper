using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

public sealed class ExportDialogViewModelTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly SimulationSystem _systemB;

    public ExportDialogViewModelTests()
    {
        _systemB = _sample.System("System B");
    }

    [Fact]
    public void Opens_WithEverythingButCheck_GroupedLikeTheSheet_AndAPreview()
    {
        ExportDialogViewModel export = Open();

        Assert.Equal("Export System B", export.Title);
        Assert.Equal(["Entity", "Custom columns", "SISO"], export.Groups.Select(g => g.Title));
        Assert.Equal(["Entity Name", "Entity Type", "RCS (dBsm)", "IR (W/sr)", "ABC", "SISO Entity Type", "SISO Name", "SISO Status"], export.PreviewHeaders);
        Assert.Equal(ExportDialogViewModel.PreviewRowCount, export.PreviewRows.Count);
        Assert.True(export.CanImportBack);
        Assert.False(export.IsFiltered);
        Assert.StartsWith("Entity Name,Entity Type,", export.PreviewText, StringComparison.Ordinal);
    }

    [Fact]
    public void QuickPicks_AndEntityNameIsAlwaysIncluded()
    {
        ExportDialogViewModel export = Open();
        ExportColumnOptionViewModel name = export.Groups[0].Options[0];

        Assert.Equal((false, false, false), (export.IsForReimportPicked, export.IsEverythingPicked, export.IsClearPicked));

        export.ClearColumnsCommand.Execute(null);
        Assert.Equal(["Entity Name"], export.PreviewHeaders);
        Assert.True(export.IsClearPicked);
        Assert.False(export.CanImportBack);
        Assert.StartsWith("This file can’t be imported back.", export.ImportBackText, StringComparison.Ordinal);

        name.IsChecked = false;
        Assert.True(name.IsChecked);

        export.ChooseEverythingCommand.Execute(null);
        Assert.Equal("Check", export.PreviewHeaders[^1]);
        Assert.Equal((false, true, false), (export.IsForReimportPicked, export.IsEverythingPicked, export.IsClearPicked));

        export.ChooseForReimportCommand.Execute(null);
        Assert.Equal(["Entity Name", "Entity Type", "RCS (dBsm)", "IR (W/sr)", "ABC", "SISO Entity Type"], export.PreviewHeaders);
        Assert.True(export.CanImportBack);
        Assert.True(export.IsForReimportPicked);
    }

    [Fact]
    public void RememberedColumns_AreTickedAgain()
    {
        ExportDialogViewModel export = Open(remembered: ["SISO Entity Type", "Entity Type"]);

        Assert.True(export.RememberColumns);
        Assert.Equal(["Entity Name", "Entity Type", "SISO Entity Type"], export.ChosenColumns.Select(c => c.Header));
    }

    [Fact]
    public void OnlyTheRowsShown_WhenFiltered()
    {
        ExportDialogViewModel export = Open(shown: [_systemB.Entities[2]]);
        Assert.True(export.IsFiltered);
        Assert.Equal("All rows · 9 entities", export.AllRowsText);

        export.OnlyShownRows = true;

        Assert.Equal(["Fighter_Gen4_C"], export.BuildTable().Rows.Select(r => r[0].Text));
        Assert.False(export.AllRows);
    }

    [Fact]
    public void Excel_ShowsTheTablePreview_CsvTheText()
    {
        ExportDialogViewModel export = Open();
        Assert.Equal(("Preview · first lines of the file", true), (export.PreviewTitle, export.IsCsv));

        export.IsExcel = true;

        Assert.Equal(("Preview · first rows of the sheet", false), (export.PreviewTitle, export.IsCsv));
    }

    [Fact]
    public void MappingExport_IsOffWhileACodeIsNotInTheList()
    {
        _sample.Workbook.SetEntitySiso(_systemB.Id, _sample.Entity("System B", "Truck_Cargo_B").Id, "1:9:9:9:9:9:9");
        var export = new MappingExportDialogViewModel(_sample.Workbook, _systemB);

        Assert.False(export.CanExport);
        Assert.True(export.HasProblems);
        Assert.StartsWith("1 entity has a SISO type that isn’t in the list", export.ProblemText, StringComparison.Ordinal);
        Assert.Contains("Truck_Cargo_B: 1:9:9:9:9:9:9", export.ProblemText, StringComparison.Ordinal);

        export.SelectedSystem = _sample.System("System A");
        Assert.True(export.CanExport);
        Assert.Equal(["Entity Name", "Entity Type", "SISO Entity Type"], export.PreviewHeaders);
        Assert.Equal(["Fighter_RedA", "01:002:045:010:003:000:000", "1:2:222:1:3:0:0"], export.PreviewRows[0]);

        export.IncludeSisoName = true;
        Assert.Equal("SISO Name", export.PreviewHeaders[^1]);
    }

    private ExportDialogViewModel Open(IReadOnlyList<NativeEntity>? shown = null, IReadOnlyList<string>? remembered = null) =>
        new(_sample.Workbook, _systemB, shown ?? _systemB.Entities, remembered);
}
