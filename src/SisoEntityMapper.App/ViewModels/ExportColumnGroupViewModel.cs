namespace SisoEntityMapper.App.ViewModels;

/// <summary>A titled group of column tick boxes in the Export dialog (Entity, Custom Columns, SISO).</summary>
public sealed record ExportColumnGroupViewModel(string Title, IReadOnlyList<ExportColumnOptionViewModel> Options);
