using System.Windows.Input;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>A filter that is on, shown as a chip under the toolbar, e.g. "Country: 225 United States of America (USA)", with × to remove it.</summary>
public sealed record FilterChipViewModel(string Text, ICommand Remove);
