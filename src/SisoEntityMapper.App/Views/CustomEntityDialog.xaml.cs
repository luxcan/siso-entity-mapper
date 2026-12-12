using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Asks for a new custom SISO entity, one box per code field (Kind … Extra; a blank box is 0), and its SISO name.
/// Typing ':' or '.' moves to the next box and Backspace in an empty box to the previous one; pasting a whole code
/// fills the boxes from the one pasted into. The apply callback returns an error to show, or null to close.
/// </summary>
public partial class CustomEntityDialog : Window
{
    private static readonly string[] s_fieldNames =
        [Strings.Kind, Strings.Domain, Strings.Country, Strings.Category, Strings.Subcategory, Strings.Specific, Strings.Extra];

    private readonly Func<IReadOnlyList<string>, string, string?> _apply;
    private readonly TextBox[] _fields = new TextBox[s_fieldNames.Length];

    public CustomEntityDialog(IReadOnlyList<string> initialFields, string hint, Func<IReadOnlyList<string>, string, string?> apply)
    {
        ArgumentNullException.ThrowIfNull(initialFields);
        ArgumentOutOfRangeException.ThrowIfNotEqual(initialFields.Count, s_fieldNames.Length);
        _apply = apply;
        InitializeComponent();
        HintText.Text = hint;
        BuildFields(initialFields);
        UpdatePreview();
        Loaded += (_, _) =>
        {
            _fields[0].Focus();
            _fields[0].SelectAll();
        };
    }

    private IReadOnlyList<string> FieldTexts => _fields.Select(f => f.Text.Trim()).ToList();

    private void BuildFields(IReadOnlyList<string> initialFields)
    {
        for (int i = 0; i < _fields.Length; i++)
        {
            if (i > 0)
            {
                FieldGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var colon = new TextBlock { Text = ":", Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
                Grid.SetRow(colon, 1);
                Grid.SetColumn(colon, FieldGrid.ColumnDefinitions.Count - 1);
                FieldGrid.Children.Add(colon);
            }

            FieldGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int column = FieldGrid.ColumnDefinitions.Count - 1;
            int max = SisoEntityType.MaxValueOf(i);

            var box = new TextBox
            {
                Text = initialFields[i],
                MaxLength = max.ToString(CultureInfo.InvariantCulture).Length,
                TextAlignment = TextAlignment.Center,
                Tag = i,
            };
            Typography.SetNumeralAlignment(box, FontNumeralAlignment.Tabular);
            AutomationProperties.SetName(box, s_fieldNames[i]);
            box.PreviewTextInput += OnFieldTextInput;
            box.PreviewKeyDown += OnFieldKeyDown;
            box.TextChanged += (_, _) => UpdatePreview();
            DataObject.AddPastingHandler(box, OnFieldPasting);
            _fields[i] = box;

            var label = new Label { Content = s_fieldNames[i], Target = box, Style = (Style)FindResource("FieldLabel") };
            var range = new TextBlock
            {
                Text = string.Create(CultureInfo.InvariantCulture, $"0–{max}"),
                FontSize = 11,
                Foreground = (System.Windows.Media.Brush)FindResource("SecondaryTextBrush"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 3, 0, 0),
            };
            AddToGrid(label, 0, column);
            AddToGrid(box, 1, column);
            AddToGrid(range, 2, column);
        }
    }

    private void AddToGrid(UIElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        FieldGrid.Children.Add(element);
    }

    private static int IndexOf(object sender) => (int)((TextBox)sender).Tag;

    // Digits only; ':' or '.' moves on, like typing the separator of a code.
    private void OnFieldTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.Text is ":" or ".")
        {
            MoveTo(IndexOf(sender) + 1);
            e.Handled = true;
            return;
        }

        e.Handled = !e.Text.All(char.IsAsciiDigit);
    }

    private void OnFieldKeyDown(object sender, KeyEventArgs e)
    {
        var box = (TextBox)sender;
        if (e.Key == Key.Back && box.Text.Length == 0)
        {
            MoveTo(IndexOf(sender) - 1);
            e.Handled = true;
        }
    }

    // A pasted code ("1:2:222:3" or "1.2.222.3") fills this box and the ones after it.
    private void OnFieldPasting(object sender, DataObjectPastingEventArgs e)
    {
        e.CancelCommand();
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string text)
        {
            return;
        }

        string[] parts = text.Trim().Replace('.', ':').Split(':');
        int first = IndexOf(sender);
        for (int i = 0; i < parts.Length && first + i < _fields.Length; i++)
        {
            _fields[first + i].Text = new string(parts[i].Trim().Where(char.IsAsciiDigit).ToArray());
        }

        MoveTo(Math.Min(first + parts.Length, _fields.Length) - 1);
    }

    private void MoveTo(int index)
    {
        if (index < 0 || index >= _fields.Length)
        {
            return;
        }

        _fields[index].Focus();
        _fields[index].SelectAll();
    }

    private void UpdatePreview()
    {
        IReadOnlyList<string> texts = FieldTexts;
        CodePreview.Text = string.Format(CultureInfo.CurrentCulture, Strings.CustomEntityPreview, SisoListSheetViewModel.CodeTextFromFields(texts));
        string? problem = texts.Select((t, i) => t.Length == 0 ? null : SisoEntityType.FieldProblem(i, t)).FirstOrDefault(p => p is not null);
        ShowError(problem);
    }

    private void ShowError(string? error)
    {
        ErrorText.Text = error ?? string.Empty;
        ErrorText.Visibility = error is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnConfirm(object sender, RoutedEventArgs e)
    {
        string? error = _apply(FieldTexts, NameInput.Text);
        if (error is null)
        {
            DialogResult = true;
            return;
        }

        ShowError(error);
    }
}
