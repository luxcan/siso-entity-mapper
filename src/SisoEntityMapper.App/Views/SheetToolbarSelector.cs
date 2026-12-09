using System.Windows;
using System.Windows.Controls;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>Picks the toolbar commands of the active sheet (the sheet itself uses its implicit template).</summary>
public sealed class SheetToolbarSelector : DataTemplateSelector
{
    public DataTemplate? SystemTemplate { get; set; }

    public DataTemplate? SisoListTemplate { get; set; }

    public DataTemplate? SisoMappingTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item switch
    {
        SystemSheetViewModel => SystemTemplate,
        SisoListSheetViewModel => SisoListTemplate,
        SisoMappingSheetViewModel => SisoMappingTemplate,
        _ => null,
    };
}
