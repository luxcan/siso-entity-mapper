using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The details pane: everything about one SISO entity type (the one in the selected row): its name and code, where it
/// comes from, where it sits in the list, what each field of its code means, who uses it, and the types around it.
/// </summary>
public sealed partial class SisoTypeDetailsViewModel(ISisoTypeNavigator navigator) : ObservableObject
{
    /// <summary>How many children, siblings or users are listed before "and N more".</summary>
    public const int ShownItems = 6;

    private const int FirstNamedByListField = 3; // Category; Kind, Domain and Country are named by SISO-REF-010 tables
    private const int CountryField = 2;

    private static readonly TimeSpan s_copiedShownFor = TimeSpan.FromSeconds(1.5);

    private readonly ISisoTypeNavigator _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
    private Workbook? _workbook;
    private SisoEntry? _shownEntry;
    private bool _hasRow;
    private bool _isUnmapped;

    /// <summary>The type shown, or null (nothing selected, or the row has no SISO entity type).</summary>
    public SisoEntityType? Code { get; private set; }

    [ObservableProperty]
    public partial bool HasType { get; private set; }

    /// <summary>What the pane says when it has no type: select a row, or this row has none.</summary>
    [ObservableProperty]
    public partial string EmptyText { get; private set; } = Strings.DetailsEmpty;

    [ObservableProperty]
    public partial bool IsInList { get; private set; }

    [ObservableProperty]
    public partial bool IsDeprecated { get; private set; }

    /// <summary>Shown for a moment after Copy Code.</summary>
    [ObservableProperty]
    public partial bool IsCopied { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CodeText { get; private set; } = string.Empty;

    /// <summary>"Imported · SISO-REF-010-v37 (2026-05-25)", "Custom" or "Not in SISO Entity List".</summary>
    [ObservableProperty]
    public partial string SourceText { get; private set; } = string.Empty;

    /// <summary>"Added with SISO-REF-010-v38 (2026-11-16)"; empty for a custom type or when not known.</summary>
    [ObservableProperty]
    public partial string AddedWithText { get; private set; } = string.Empty;

    /// <summary>"Deprecated with SISO-REF-010-v38 (2026-11-16)"; empty when the type itself is not deprecated.</summary>
    [ObservableProperty]
    public partial string DeprecatedWithText { get; private set; } = string.Empty;

    /// <summary>"Current" or "Deprecated" for imported types; empty otherwise.</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>Why the status is not current (hover text on the status tag); empty when it is.</summary>
    [ObservableProperty]
    public partial string StatusTip { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<DetailLinkViewModel> Path { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<DetailFieldViewModel> Fields { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<DetailLinkViewModel> UsedBy { get; private set; } = [];

    [ObservableProperty]
    public partial string UsedByText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<DetailLinkViewModel> Children { get; private set; } = [];

    [ObservableProperty]
    public partial string ChildrenText { get; private set; } = string.Empty;

    /// <summary>"and 9 more" after the links, or empty.</summary>
    [ObservableProperty]
    public partial string ChildrenMoreText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<DetailLinkViewModel> Siblings { get; private set; } = [];

    [ObservableProperty]
    public partial string SiblingsMoreText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SiblingsText { get; private set; } = string.Empty;

    /// <summary>
    /// Shows <paramref name="code"/> from <paramref name="workbook"/>. <paramref name="entry"/> is the selected row's own
    /// entry when the row is one (a custom entry can share an imported one's code); <paramref name="hasRow"/> says a row
    /// is selected, so a row without a type is told apart from no selection; <paramref name="isUnmapped"/> says the row's
    /// SISO entity type is left blank on purpose, rather than not valid. A null workbook lets go of the last one.
    /// </summary>
    public void Show(Workbook? workbook, SisoEntityType? code, SisoEntry? entry = null, bool hasRow = false, bool isUnmapped = false)
    {
        _workbook = workbook;
        Code = workbook is null ? null : entry?.Code ?? code;
        _shownEntry = workbook is null ? null : entry;
        _hasRow = workbook is not null && hasRow;
        _isUnmapped = isUnmapped;
        Refresh();
    }

    /// <summary>Rebuilds the pane after the workbook changed (a rename, a new mapping, a re-import).</summary>
    public void Refresh()
    {
        if (_workbook is null || Code is not { } code)
        {
            Clear();
            return;
        }

        SisoEntityList list = _workbook.SisoList;
        SisoEntry? entry = _shownEntry is { } own && IsStillListed(own) ? own : list.TryGet(code, out SisoEntry found) ? found : null;
        HasType = true;
        IsInList = entry is not null;
        SisoStatus status = _workbook.SisoFieldNames.StatusOf(code, entry?.IsDeprecated == true);
        IsDeprecated = status != SisoStatus.Current;
        CodeText = code.ToString();
        Title = entry is null ? Strings.DetailsNotInList : SisoNameParts.Of(entry.Name).Own;
        SourceText = entry is null ? Strings.DetailsNotInListSource
            : entry.IsCustom ? Strings.Custom
            : string.Format(CultureInfo.CurrentCulture, Strings.DetailsImportedFormat, _workbook.SisoVersion.Length == 0 ? Strings.SisoRef010 : _workbook.SisoVersion);
        AddedWithText = string.IsNullOrEmpty(entry?.AddedWith) ? string.Empty
            : string.Format(CultureInfo.CurrentCulture, Strings.DetailsAddedWithFormat, entry.AddedWith);
        DeprecatedWithText = string.IsNullOrEmpty(entry?.DeprecatedWith) ? string.Empty
            : string.Format(CultureInfo.CurrentCulture, Strings.DetailsDeprecatedWithFormat, entry.DeprecatedWith);
        StatusText = status != SisoStatus.Current ? SisoStatusTexts.Of(status)
            : entry is null || entry.IsCustom ? string.Empty
            : Strings.DetailsCurrent;
        StatusTip = SisoStatusTexts.TipOf(status, code, _workbook.SisoFieldNames);
        Path = BuildPath(code, entry is null ? CodeText : Title);
        Fields = BuildFields(code);
        BuildUsedBy(code);
        BuildNearby(code);
    }

    [RelayCommand]
    private async Task CopyCodeAsync()
    {
        if (Code is not { } code || !_navigator.CopyText(code.ToString()))
        {
            return;
        }

        IsCopied = true;
        await Task.Delay(s_copiedShownFor);
        IsCopied = false;
    }

    private bool IsStillListed(SisoEntry entry) =>
        entry.IsCustom ? _workbook!.SisoList.FindCustom(entry.Code) is not null : _workbook!.SisoList.TryGet(entry.Code, out SisoEntry found) && !found.IsCustom;

    private void Clear()
    {
        HasType = false;
        EmptyText = !_hasRow ? Strings.DetailsEmpty : _isUnmapped ? Strings.DetailsNotMapped : Strings.DetailsNoType;
        IsInList = false;
        IsDeprecated = false;
        Title = CodeText = SourceText = AddedWithText = DeprecatedWithText = StatusText = StatusTip = UsedByText = ChildrenText = SiblingsText = ChildrenMoreText = SiblingsMoreText = string.Empty;
        Fields = [];
        Path = UsedBy = Children = Siblings = [];
    }

    /// <summary>Kind › Domain › Country (by name), then the entries above it (links), then the type itself.</summary>
    private List<DetailLinkViewModel> BuildPath(SisoEntityType code, string self)
    {
        var path = GroupNames(code).Select(name => new DetailLinkViewModel(name)).ToList();
        path.AddRange(SisoHierarchy.Ancestors(_workbook!.SisoList, code).Select(EntryLink));
        path.Add(new DetailLinkViewModel(self, IsEmphasis: true));
        return path;
    }

    /// <summary>The names of the code's Kind, Domain and Country, those SISO-REF-010 names; Country 0 reads "No country".</summary>
    private List<string> GroupNames(SisoEntityType code)
    {
        SisoFieldNames names = _workbook!.SisoFieldNames;
        string? country = SisoFieldTexts.CountryOf(names, code.Country);
        return new[] { names.KindName(code.Kind), names.DomainName(code.Kind, code.Domain), country }.OfType<string>().ToList();
    }

    private List<DetailFieldViewModel> BuildFields(SisoEntityType code)
    {
        SisoFieldNames names = _workbook!.SisoFieldNames;
        int naming = Enumerable.Range(FirstNamedByListField, 7 - FirstNamedByListField).LastOrDefault(f => code.FieldAt(f) != 0, -1);
        var fields = new List<DetailFieldViewModel>();
        for (int field = 0; field < 7; field++)
        {
            int value = code.FieldAt(field);
            string? meaning = field switch
            {
                0 => names.KindName(value),
                1 => names.DomainName(code.Kind, value),
                CountryField when value == 0 && names.CountryName(0) is { } other => string.Format(CultureInfo.CurrentCulture, Strings.DetailsNoCountryFormat, other),
                CountryField => names.CountryName(value),
                _ => value == 0 ? Strings.DetailsNotSpecified : LevelName(code, field),
            };
            bool deprecated = field switch
            {
                0 => names.DeprecatedKinds.Contains(value),
                1 => names.IsDomainDeprecated(code.Kind, value),
                CountryField => names.DeprecatedCountries.Contains(value),
                _ => false,
            };
            if (deprecated && meaning is not null)
            {
                meaning = string.Format(CultureInfo.CurrentCulture, Strings.DetailsDeprecatedValueFormat, meaning);
            }

            bool unset = field >= FirstNamedByListField && value == 0;
            fields.Add(new DetailFieldViewModel(
                SisoEntityType.FieldNameOf(field), value.ToString(CultureInfo.CurrentCulture), meaning ?? Strings.DetailsNoName, field == naming, unset));
        }

        return fields;
    }

    /// <summary>The own name of the entry the code has down to <paramref name="field"/> (lower fields 0), e.g. Category 80 → "Motorcycle".</summary>
    private string LevelName(SisoEntityType code, int field)
    {
        SisoEntityType level = code;
        for (int lower = field + 1; lower < 7; lower++)
        {
            level = level.WithField(lower, 0);
        }

        return _workbook!.SisoList.TryGet(level, out SisoEntry entry) ? SisoNameParts.Of(entry.Name).Own : Strings.DetailsNotListed;
    }

    /// <summary>
    /// "System A · R_Tank"; with the entity type, "System A · R_Tank (20:100:7:1:0:0:0)", when the system has another
    /// entity of that name (the same name is allowed with a different type), so the two can be told apart.
    /// </summary>
    private static string UserText(SimulationSystem system, NativeEntity entity)
    {
        bool shared = system.Entities.Any(e => e.Id != entity.Id && string.Equals(e.Name, entity.Name, StringComparison.OrdinalIgnoreCase));
        if (!shared)
        {
            return string.Format(CultureInfo.CurrentCulture, Strings.DetailsUserFormat, system.Name, entity.Name);
        }

        string type = entity.EntityType.IsEmpty ? Strings.DetailsNoEntityType : entity.EntityType.Value;
        return string.Format(CultureInfo.CurrentCulture, Strings.DetailsUserTypedFormat, system.Name, entity.Name, type);
    }

    /// <summary>The entities that map to it, as links to their rows (several in a system are fine).</summary>
    private void BuildUsedBy(SisoEntityType code)
    {
        IReadOnlyList<(SimulationSystem System, NativeEntity Entity)> users = _workbook!.EntitiesMappedTo(code);
        UsedBy = users.Take(ShownItems)
            .Select(u => new DetailLinkViewModel(UserText(u.System, u.Entity), new RelayCommand(() => _navigator.RevealEntity(u.System.Id, u.Entity.Id))))
            .ToList();
        string summary = users.Count switch
        {
            0 => Strings.DetailsNotUsed,
            _ => string.Format(CultureInfo.CurrentCulture, CountText.Choose(users.Count, Strings.DetailsUsedByOne, Strings.DetailsUsedByMany), users.Count),
        };
        UsedByText = users.Count > ShownItems ? summary + Environment.NewLine + More(users.Count - ShownItems) : summary;
    }

    /// <summary>The types under it; the others under its parent, or, for a top-level type, the others in its Kind, Domain and Country.</summary>
    private void BuildNearby(SisoEntityType code)
    {
        SisoEntityList list = _workbook!.SisoList;
        IReadOnlyList<SisoEntry> children = SisoHierarchy.Children(list, code);
        Children = InlineLinks(children);
        ChildrenText = children.Count == 0
            ? Strings.DetailsNoChildren
            : string.Format(CultureInfo.CurrentCulture, Strings.DetailsChildrenFormat, children.Count);
        ChildrenMoreText = MoreText(children.Count);

        SisoEntry? parent = SisoHierarchy.Parent(list, code);
        List<SisoEntry> siblings = (parent is null ? SisoHierarchy.Roots(list, code) : SisoHierarchy.Children(list, parent.Code))
            .Where(e => e.Code != code)
            .ToList();
        string group = parent is not null ? SisoNameParts.Of(parent.Name).Own
            : GroupNames(code) is { Count: > 0 } names ? string.Join(" › ", names)
            : string.Join(':', code.Kind, code.Domain, code.Country);
        Siblings = InlineLinks(siblings);
        SiblingsText = siblings.Count == 0
            ? string.Empty
            : string.Format(CultureInfo.CurrentCulture, parent is null ? Strings.DetailsGroupSiblingsFormat : Strings.DetailsSiblingsFormat, CountText.Plural(siblings.Count, Strings.CountOther, Strings.CountOthers), group);
        SiblingsMoreText = MoreText(siblings.Count);
    }

    /// <summary>The first few entries as a comma-separated row of links.</summary>
    private List<DetailLinkViewModel> InlineLinks(IReadOnlyList<SisoEntry> entries)
    {
        List<DetailLinkViewModel> links = entries.Take(ShownItems).Select(EntryLink).ToList();
        if (links.Count > 0)
        {
            links[^1] = links[^1] with { IsLast = true };
        }

        return links;
    }

    private DetailLinkViewModel EntryLink(SisoEntry entry) =>
        new(SisoNameParts.Of(entry.Name).Own, new RelayCommand(() => _navigator.RevealSisoEntry(entry)), entry.Code.ToString());

    private static string MoreText(int count) => count > ShownItems ? More(count - ShownItems) : string.Empty;

    private static string More(int count) => string.Format(CultureInfo.CurrentCulture, Strings.DetailsMoreFormat, count);
}
