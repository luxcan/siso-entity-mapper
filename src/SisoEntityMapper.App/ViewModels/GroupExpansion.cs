namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// Which groups of a grouped sheet are open. A sheet starts with every group open (system sheets, SISO Mapping) or closed
/// (the SISO Entity List, with its 27,000 rows); <see cref="Toggled"/> holds the groups the user turned the other way,
/// by the code part of the divider's text ("Kind 1", "Domain 1:2", "Category 1:2:*:50": unique, and kept when an entry
/// or field is renamed), and the sheet saves it with the workbook on each
/// <see cref="Changed"/>. While searching (<see cref="ShowAll"/>) every group shows open, so no hit hides in a closed
/// one; a group closed during the search stays closed only until the search ends, and nothing of it is saved.
/// </summary>
public sealed class GroupExpansion
{
    private readonly HashSet<string> _toggled;
    private readonly HashSet<string> _closedWhileShowingAll = new(StringComparer.Ordinal);
    private bool _showAll;

    public GroupExpansion(bool collapsedByDefault, IEnumerable<string>? toggled = null)
    {
        CollapsedByDefault = collapsedByDefault;
        _toggled = new HashSet<string>((toggled ?? []).Select(KeyOf), StringComparer.Ordinal);
    }

    /// <summary>A group's key: its divider text without the name before " · " (the code, which a rename leaves alone).</summary>
    public static string KeyOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int dot = name.LastIndexOf(" · ", StringComparison.Ordinal);
        return dot < 0 ? name : name[(dot + 3)..];
    }

    /// <summary>The saved state changed: a group opened or closed, or a reveal opened one. The sheet saves it.</summary>
    public event EventHandler? Changed;

    /// <summary>What the dividers show changed (any change, the search's too): they show the new state.</summary>
    public event EventHandler? Redrawn;

    public bool CollapsedByDefault { get; }

    /// <summary>The groups turned from the default state (what is saved).</summary>
    public IReadOnlyCollection<string> Toggled => _toggled;

    /// <summary>While on (a search), every group shows open but those closed meanwhile; the saved state is kept as it was.</summary>
    public bool ShowAll
    {
        get => _showAll;
        set
        {
            if (_showAll == value)
            {
                return;
            }

            _showAll = value;
            _closedWhileShowingAll.Clear();
            Redrawn?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Whether a group shows open; a level the group does not have (empty name) always does.</summary>
    public bool IsExpanded(string name)
    {
        name = KeyOf(name);
        return name.Length == 0 || (_showAll ? !_closedWhileShowingAll.Contains(name) : IsSavedExpanded(name));
    }

    /// <summary>Opens or closes a group (a click on its divider).</summary>
    public void Set(string name, bool expanded)
    {
        name = KeyOf(name);
        if (name.Length == 0 || IsExpanded(name) == expanded)
        {
            return;
        }

        if (_showAll)
        {
            _ = expanded ? _closedWhileShowingAll.Remove(name) : _closedWhileShowingAll.Add(name);
            Redrawn?.Invoke(this, EventArgs.Empty);
            return;
        }

        SetSaved(name, expanded);
        Changed?.Invoke(this, EventArgs.Empty);
        Redrawn?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Opens every group a row sits in, so going to the row (a link, a problem, a new entry) shows it.</summary>
    public void Expand(IEnumerable<string> names)
    {
        bool saved = false, shown = false;
        foreach (string name in names.Select(KeyOf).Where(n => n.Length > 0))
        {
            shown |= _closedWhileShowingAll.Remove(name);
            if (!IsSavedExpanded(name))
            {
                SetSaved(name, expanded: true);
                saved = true;
            }
        }

        if (saved)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        if (saved || shown)
        {
            Redrawn?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool IsSavedExpanded(string name) => _toggled.Contains(name) == CollapsedByDefault;

    private void SetSaved(string name, bool expanded)
    {
        if (expanded == CollapsedByDefault)
        {
            _toggled.Add(name);
        }
        else
        {
            _toggled.Remove(name);
        }
    }
}
