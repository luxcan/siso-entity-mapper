using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The "By code" part of a sheet's Filters panel: Kind, Domain, Country and Category. They match the numbers of a SISO
/// entity type's code, never names. Each lists only the values found under the ones chosen to its left, with counts and
/// the names worked out from the code (like Parent). Domain waits for a Kind (SISO has a Domain table per Kind), and
/// Category for Kind, Domain and Country (its names are the entries at that code).
/// </summary>
public sealed partial class SisoCodeFilterViewModel : ObservableObject
{
    /// <summary>A field's "All".</summary>
    public const int AnyValue = -1;

    private const int Fields = 4; // Kind, Domain, Country, Category

    private readonly Func<Workbook> _workbook;
    private readonly Func<IEnumerable<SisoEntityType>> _codes;
    private bool _updating;

    /// <param name="workbook">The open workbook (for the SISO-REF-010 names and the entries that name categories).</param>
    /// <param name="codes">The SISO entity types of the sheet's rows, which the choices are taken from.</param>
    public SisoCodeFilterViewModel(Func<Workbook> workbook, Func<IEnumerable<SisoEntityType>> codes)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(codes);
        _workbook = workbook;
        _codes = codes;
    }

    /// <summary>A filter was chosen or cleared (not raised while the choices are being worked out).</summary>
    public event EventHandler? Changed;

    [ObservableProperty]
    public partial int KindFilter { get; set; } = AnyValue;

    [ObservableProperty]
    public partial int DomainFilter { get; set; } = AnyValue;

    [ObservableProperty]
    public partial int CountryFilter { get; set; } = AnyValue;

    [ObservableProperty]
    public partial int CategoryFilter { get; set; } = AnyValue;

    [ObservableProperty]
    public partial IReadOnlyList<FieldOption> KindOptions { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FieldOption> DomainOptions { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FieldOption> CountryOptions { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FieldOption> CategoryOptions { get; private set; } = [];

    [ObservableProperty]
    public partial bool IsDomainFilterEnabled { get; private set; }

    [ObservableProperty]
    public partial bool IsCategoryFilterEnabled { get; private set; }

    /// <summary>Any of the four is chosen.</summary>
    public bool IsActive => Values.Any(v => v != AnyValue);

    private int[] Values => [KindFilter, DomainFilter, CountryFilter, CategoryFilter];

    /// <summary>Whether a row's type passes; a row without a type passes only while nothing is chosen.</summary>
    public bool Matches(SisoEntityType? code)
    {
        int[] values = Values;
        if (code is not { } type)
        {
            return values.All(v => v == AnyValue);
        }

        for (int field = 0; field < Fields; field++)
        {
            if (values[field] != AnyValue && type.FieldAt(field) != values[field])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>All four back to All (without <see cref="Changed"/>: the sheet re-applies its filters itself).</summary>
    public void Clear()
    {
        _updating = true;
        KindFilter = DomainFilter = CountryFilter = CategoryFilter = AnyValue;
        _updating = false;
        Rebuild(keepChoices: false);
    }

    /// <summary>
    /// Works out the choices again because the rows or the SISO-REF-010 names changed. The choices made stay, even when no
    /// row has that value any more (it is listed with a count of 0): an edit never takes a filter away by itself.
    /// </summary>
    public void Refresh() => Rebuild(keepChoices: true);

    /// <summary>
    /// Works out each field's choices from the rows that match the fields to its left. A field that cannot be chosen yet
    /// goes back to All; so does a choice that is not under the new ones to its left, unless <paramref name="keepChoices"/>.
    /// </summary>
    private void Rebuild(bool keepChoices)
    {
        _updating = true;
        try
        {
            var options = new List<FieldOption>[Fields];
            List<SisoEntityType> codes = _codes().ToList();
            for (int field = 0; field < Fields; field++)
            {
                options[field] = IsOpen(field) ? Options(field, codes) : [Waiting(field)];
                int chosen = Values[field];
                if (chosen != AnyValue && options[field].All(o => o.Value != chosen))
                {
                    if (keepChoices && IsOpen(field))
                    {
                        int at = options[field].FindIndex(1, o => o.Value > chosen); // in value order, after All
                        options[field].Insert(at < 0 ? options[field].Count : at, Option(field, chosen, count: 0));
                    }
                    else
                    {
                        Set(field, AnyValue);
                        chosen = AnyValue;
                    }
                }

                if (chosen != AnyValue)
                {
                    codes = codes.Where(c => c.FieldAt(field) == chosen).ToList();
                }
            }

            IsDomainFilterEnabled = IsOpen(1);
            IsCategoryFilterEnabled = IsOpen(3);
            KindOptions = options[0];
            DomainOptions = options[1];
            CountryOptions = options[2];
            CategoryOptions = options[3];

            // A dropdown whose list was just replaced has lost its selection: show each filter's value in it again.
            OnPropertyChanged(nameof(KindFilter));
            OnPropertyChanged(nameof(DomainFilter));
            OnPropertyChanged(nameof(CountryFilter));
            OnPropertyChanged(nameof(CategoryFilter));
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>A chip per chosen field, e.g. "Country: 225 United States of America (USA)"; × sets it back to All.</summary>
    public IEnumerable<FilterChipViewModel> Chips()
    {
        string[] names = [Strings.Kind, Strings.Domain, Strings.Country, Strings.Category];
        IReadOnlyList<FieldOption>[] options = [KindOptions, DomainOptions, CountryOptions, CategoryOptions];
        int[] values = Values;
        for (int field = 0; field < Fields; field++)
        {
            int chosen = values[field];
            if (chosen == AnyValue)
            {
                continue;
            }

            string number = chosen.ToString(CultureInfo.CurrentCulture);
            string name = options[field].FirstOrDefault(o => o.Value == chosen)?.Name ?? number;
            string value = name == number ? number : string.Format(CultureInfo.CurrentCulture, Strings.FieldValueFormat, chosen, name);
            int clear = field;
            yield return new FilterChipViewModel(
                string.Format(CultureInfo.CurrentCulture, Strings.ChipFormat, names[field], value),
                new RelayCommand(() => Set(clear, AnyValue)));
        }
    }

    partial void OnKindFilterChanged(int value) => OnChosen();

    partial void OnDomainFilterChanged(int value) => OnChosen();

    partial void OnCountryFilterChanged(int value) => OnChosen();

    partial void OnCategoryFilterChanged(int value) => OnChosen();

    private void OnChosen()
    {
        if (_updating)
        {
            return;
        }

        Rebuild(keepChoices: false); // a new Kind can leave a Domain that is not under it: that one goes back to All
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Set(int field, int value)
    {
        switch (field)
        {
            case 0: KindFilter = value; break;
            case 1: DomainFilter = value; break;
            case 2: CountryFilter = value; break;
            default: CategoryFilter = value; break;
        }
    }

    /// <summary>Whether a field can be chosen yet: Domain after Kind; Category after Kind, Domain and Country.</summary>
    private bool IsOpen(int field) => field switch
    {
        1 => KindFilter != AnyValue,
        3 => KindFilter != AnyValue && DomainFilter != AnyValue && CountryFilter != AnyValue,
        _ => true,
    };

    /// <summary>The one choice of a field that cannot be chosen yet, saying what to choose first.</summary>
    private static FieldOption Waiting(int field)
    {
        string text = field == 1 ? Strings.ChooseKindFirst : Strings.ChooseCountryFirst;
        return new FieldOption(AnyValue, text, text);
    }

    private List<FieldOption> Options(int field, List<SisoEntityType> codes)
    {
        string all = field switch { 0 => Strings.AllKinds, 1 => Strings.AllDomains, 2 => Strings.AllCountries, _ => Strings.AllCategories };
        var options = new List<FieldOption> { new(AnyValue, all, all) };
        options.AddRange(codes.GroupBy(c => c.FieldAt(field)).OrderBy(g => g.Key).Select(g => Option(field, g.Key, g.Count())));
        return options;
    }

    /// <summary>"222 Russia (RUS) (12)", or "222 (12)" without a name.</summary>
    private FieldOption Option(int field, int value, int count)
    {
        string? name = ValueName(field, value);
        string text = name is null
            ? string.Format(CultureInfo.CurrentCulture, Strings.FieldOptionNumberFormat, value, count)
            : string.Format(CultureInfo.CurrentCulture, Strings.FieldOptionFormat, value, name, count);
        return new FieldOption(value, text, name ?? value.ToString(CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// A value's name, worked out from the code like Parent: Kind and Country from the SISO-REF-010 tables, Domain from
    /// the chosen Kind's table, Category from the entry at Kind:Domain:Country:Category:0:0:0. Null when it has none.
    /// </summary>
    private string? ValueName(int field, int value)
    {
        Workbook workbook = _workbook();
        SisoFieldNames names = workbook.SisoFieldNames;
        switch (field)
        {
            case 0:
                return names.KindName(value);
            case 1: // only asked once a Kind is chosen
                return names.DomainName(KindFilter, value);
            case 2:
                return names.CountryName(value);
            default: // only asked once Kind, Domain and Country are chosen
                var category = new SisoEntityType((byte)KindFilter, (byte)DomainFilter, (ushort)CountryFilter, (byte)value, 0, 0, 0);
                return workbook.SisoList.TryGet(category, out SisoEntry entry) ? SisoEntry.OwnNameOf(entry.Name) : null;
        }
    }
}
