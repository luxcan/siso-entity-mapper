using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>An entity listed in a system's cell on the SISO Mapping sheet; clicking it opens its row on the system sheet.</summary>
public sealed class MappedEntityViewModel
{
    internal MappedEntityViewModel(NativeEntity entity, Action reveal)
    {
        Name = entity.Name;
        EntityTypeText = entity.EntityType.Value;
        RevealCommand = new RelayCommand(reveal);
    }

    public string Name { get; }

    /// <summary>The entity's own entity type, as the system sheet shows it.</summary>
    public string EntityTypeText { get; }

    public IRelayCommand RevealCommand { get; }
}
