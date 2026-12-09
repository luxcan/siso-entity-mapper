using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One row of a system sheet. Setters hand the typed value to the sheet, which applies it through the workbook
/// (or rejects it with a message); the getters always show what the workbook holds.
/// A pending row is the add-row placeholder after the user started typing; it becomes an entity once it has a name.
/// </summary>
public sealed partial class EntityRowViewModel : ObservableObject
{
    private readonly SystemSheetViewModel _sheet;

    /// <summary>
    /// Never called: it only exists because the WPF grid offers its add row only for item types with a public
    /// parameterless constructor. The sheet view supplies real new rows through the grid's AddingNewItem event.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public EntityRowViewModel()
    {
        throw new NotSupportedException("Rows are created by their sheet.");
    }

    internal EntityRowViewModel(SystemSheetViewModel sheet, NativeEntity? entity)
    {
        _sheet = sheet;
        Entity = entity;
        Invalid = new InvalidCustomValues(sheet, this);
    }

    public NativeEntity? Entity { get; private set; }

    public bool IsPending => Entity is null;

    /// <summary>Sheet row number (the header is row 1); null while pending.</summary>
    public int? SheetRow { get; private set; }

    public string Name
    {
        get => Entity?.Name ?? string.Empty;
        set => _sheet.SetName(this, value);
    }

    public string EntityType
    {
        get => Entity?.EntityType.Value ?? string.Empty;
        set => _sheet.SetEntityType(this, value);
    }

    public string SisoText
    {
        get => Entity?.SisoText ?? string.Empty;
        set => _sheet.SetSisoText(this, value);
    }

    /// <summary>A custom column value, bound as "[columnId]".</summary>
    public string this[long columnId]
    {
        get => Entity?.CustomValues.GetValueOrDefault(columnId, string.Empty) ?? string.Empty;
        set => _sheet.SetCustomValue(this, columnId, value);
    }

    /// <summary>Whether a custom value does not fit its column type, bound as "Invalid[columnId]".</summary>
    public InvalidCustomValues Invalid { get; private set; }

    public bool IsFallbackTarget => Entity?.IsFallbackTarget == true;

    /// <summary>The row-header menu item: Mark or Unmark.</summary>
    public string FallbackTargetMenuText => IsFallbackTarget ? Resources.Strings.UnmarkFallbackTarget : Resources.Strings.MarkAsFallbackTarget;

    public string SisoName { get; private set; } = string.Empty;

    /// <summary>The SISO type is a custom entry (blue bold).</summary>
    public bool IsCustomSiso { get; private set; }

    public CheckKind? CheckKind { get; private set; }

    public string CheckText { get; private set; } = string.Empty;

    public TagState? Tag { get; private set; }

    internal SystemSheetViewModel Sheet => _sheet;

    [RelayCommand]
    private void Delete() => _sheet.DeleteRows([this]);

    [RelayCommand]
    private void ToggleFallbackTarget() => _sheet.ToggleFallbackTarget(this);

    internal void Attach(NativeEntity entity) => Entity = entity;

    /// <summary>Updates the calculated cells and raises change notifications for every cell.</summary>
    internal void Update(int? sheetRow, CheckResult? check, SisoEntry? entry)
    {
        SheetRow = sheetRow;
        CheckKind = check?.Kind;
        CheckText = check?.Text ?? string.Empty;
        Tag = check?.TagState;
        SisoName = entry?.Name ?? string.Empty;
        IsCustomSiso = entry?.IsCustom == true;
        Invalid = new InvalidCustomValues(_sheet, this);
        OnPropertyChanged(string.Empty);
    }
}
