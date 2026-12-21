using System.Globalization;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// A divider's count: the group's ItemCount, and whether the sheet's rows are SISO types (SISO Mapping, SISO Entity List)
/// rather than entities: "3 entities", "1 type".
/// </summary>
public sealed class GroupCountConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is not [int count, bool types] ? string.Empty
        : types ? CountText.Plural(count, Strings.CountType, Strings.CountTypes)
        : CountText.Plural(count, Strings.CountEntity, Strings.CountEntities);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>
/// A Kind, Domain or Category divider on a grouped sheet: a toggle that opens and closes its group. Checked is open.
/// The state lives in the sheet's <see cref="GroupExpansion"/>, by the divider's text, not in the button: the grid reuses
/// dividers as it scrolls and regroups, and each shows the state of the group it shows now, also after a reveal opens it.
/// </summary>
public sealed class GroupHeaderButton : ToggleButton
{
    public static readonly DependencyProperty GroupStateProperty = DependencyProperty.Register(
        nameof(GroupState), typeof(GroupExpansion), typeof(GroupHeaderButton), new PropertyMetadata(null, OnGroupStateChanged));

    private bool _showing;

    public GroupHeaderButton()
    {
        // Neither open nor closed until the sheet's state is known; the rows show meanwhile, and only a closed group hides
        // them (Styles/Sheet.xaml: showing hidden rows later costs the grid its virtualization for that layout).
        IsThreeState = false;
        IsChecked = null;
        DataContextChanged += (_, _) => ShowState();
        Unloaded += (_, _) =>
        {
            if (GroupState is { } state)
            {
                state.Redrawn -= OnStateChanged;
            }
        };
        Loaded += (_, _) =>
        {
            if (GroupState is { } state)
            {
                state.Redrawn -= OnStateChanged;
                state.Redrawn += OnStateChanged;
                ShowState();
            }
        };
    }

    /// <summary>The sheet's group state (<see cref="SheetViewModel.GroupState"/>).</summary>
    public GroupExpansion? GroupState
    {
        get => (GroupExpansion?)GetValue(GroupStateProperty);
        set => SetValue(GroupStateProperty, value);
    }

    /// <summary>The group's text, e.g. "Land · Domain 1:1"; empty for a level the last group does not have.</summary>
    public string GroupName => (DataContext as CollectionViewGroup)?.Name as string ?? string.Empty;

    protected override void OnToggle()
    {
        base.OnToggle();
        if (!_showing)
        {
            GroupState?.Set(GroupName, IsChecked == true);
        }
    }

    private static void OnGroupStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var button = (GroupHeaderButton)d;
        if (e.OldValue is GroupExpansion old)
        {
            old.Redrawn -= button.OnStateChanged;
        }

        if (e.NewValue is GroupExpansion state && button.IsLoaded)
        {
            state.Redrawn += button.OnStateChanged;
        }

        button.ShowState();
    }

    private void OnStateChanged(object? sender, EventArgs e) => ShowState();

    private void ShowState()
    {
        _showing = true;
        IsChecked = GroupState is { } state ? state.IsExpanded(GroupName) : null;
        _showing = false;
    }
}
