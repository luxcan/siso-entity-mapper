using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Dragging a system tab along the strip: past the system's drag distance the press stops being a click, the tab follows the
/// mouse, and the tabs it passes slide aside to open its place. Releasing drops it there; Esc, or losing the mouse to
/// another window, puts every tab back. The tabs slide without motion when Windows animations are off.
/// </summary>
internal sealed class TabDrag
{
    private const double DraggedOpacity = 0.85;

    private static readonly Duration s_slide = new(TimeSpan.FromMilliseconds(140));
    private static readonly IEasingFunction s_ease = new CubicEase { EasingMode = EasingMode.EaseOut };

    private readonly ItemsControl _strip;
    private readonly Action<SheetTabViewModel, int> _move;
    private FrameworkElement? _pressed;
    private Point _pressedAt;
    private Window? _window;
    private double[] _widths = [];
    private int _from;
    private int _target;

    /// <param name="strip">The tabs, laid out left to right.</param>
    /// <param name="move">Moves the tab to its new position.</param>
    public TabDrag(ItemsControl strip, Action<SheetTabViewModel, int> move)
    {
        ArgumentNullException.ThrowIfNull(strip);
        ArgumentNullException.ThrowIfNull(move);
        _strip = strip;
        _move = move;
        strip.PreviewMouseLeftButtonDown += OnPress;
        strip.PreviewMouseMove += OnMove;
        strip.PreviewMouseLeftButtonUp += OnRelease;
        strip.LostMouseCapture += OnLostCapture;
    }

    private bool IsDragging => _window is not null;

    /// <summary>The position the dragged tab takes: it goes beyond another tab once its leading edge passes that tab's middle.</summary>
    /// <param name="widths">The tabs' widths, left to right, as they were before the drag.</param>
    /// <param name="from">The dragged tab's position before the drag.</param>
    /// <param name="left">The dragged tab's left edge now, from the strip's left edge.</param>
    internal static int TargetIndex(IReadOnlyList<double> widths, int from, double left)
    {
        int target = 0;
        double start = 0;
        for (int i = 0; i < widths.Count; i++)
        {
            double middle = start + (widths[i] / 2);
            if (i < from ? left >= middle : i > from && left + widths[from] > middle)
            {
                target++;
            }

            start += widths[i];
        }

        return target;
    }

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        _pressed = _strip.ContainerFromElement((DependencyObject)e.OriginalSource) as FrameworkElement;
        _pressedAt = e.GetPosition(_strip);
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (_pressed is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        double x = e.GetPosition(_strip).X;
        if (!IsDragging)
        {
            if (Math.Abs(x - _pressedAt.X) < SystemParameters.MinimumHorizontalDragDistance)
            {
                return;
            }

            Start(_pressed);
        }

        Follow(x - _pressedAt.X);
        e.Handled = true;
    }

    private void OnRelease(object sender, MouseButtonEventArgs e)
    {
        if (!IsDragging || _pressed is null)
        {
            _pressed = null;
            return;
        }

        var tab = (SheetTabViewModel)_pressed.DataContext;
        int target = _target;
        End();
        e.Handled = true;
        _move(tab, target);
    }

    // The pressed button gives up the mouse when the drag starts, which also reaches here; only the strip's own loss ends it.
    private void OnLostCapture(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, _strip))
        {
            End();
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            End();
            e.Handled = true;
        }
    }

    private void Start(FrameworkElement pressed)
    {
        _window = Window.GetWindow(_strip);
        _window!.PreviewKeyDown += OnWindowKeyDown;
        _widths = [.. Enumerable.Range(0, _strip.Items.Count).Select(i => TabAt(i).ActualWidth)];
        _from = _target = _strip.ItemContainerGenerator.IndexFromContainer(pressed);
        for (int i = 0; i < _widths.Length; i++)
        {
            TabAt(i).RenderTransform = new TranslateTransform();
        }

        pressed.Opacity = DraggedOpacity;
        Panel.SetZIndex(pressed, 1); // over the tabs it passes
        _strip.Cursor = Cursors.SizeWE;
        _strip.CaptureMouse(); // from the button, which then takes the release for no click
    }

    private void End()
    {
        if (_window is not { } window)
        {
            return;
        }

        _window = null; // first: releasing the mouse comes back here
        window.PreviewKeyDown -= OnWindowKeyDown;
        foreach (object tab in _strip.Items)
        {
            (_strip.ItemContainerGenerator.ContainerFromItem(tab) as FrameworkElement)?.ClearValue(UIElement.RenderTransformProperty);
        }

        _pressed?.ClearValue(UIElement.OpacityProperty);
        _pressed?.ClearValue(Panel.ZIndexProperty);
        _pressed = null;
        _strip.ClearValue(FrameworkElement.CursorProperty);
        _strip.ReleaseMouseCapture();
    }

    /// <summary>Puts the dragged tab <paramref name="offset"/> from where it was, within the strip, and opens its place among the others.</summary>
    private void Follow(double offset)
    {
        double start = _widths.Take(_from).Sum();
        double left = Math.Clamp(start + offset, 0, _widths.Sum() - _widths[_from]);
        ((TranslateTransform)TabAt(_from).RenderTransform).X = left - start;

        int target = TargetIndex(_widths, _from, left);
        if (target == _target)
        {
            return;
        }

        _target = target;
        for (int i = 0; i < _widths.Length; i++)
        {
            if (i != _from)
            {
                double aside = i > _from && i <= target ? -_widths[_from] : i < _from && i >= target ? _widths[_from] : 0;
                Slide((TranslateTransform)TabAt(i).RenderTransform, aside);
            }
        }
    }

    private static void Slide(TranslateTransform tab, double x)
    {
        Duration duration = SystemParameters.ClientAreaAnimation ? s_slide : new Duration(TimeSpan.Zero);
        tab.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, duration) { EasingFunction = s_ease });
    }

    private FrameworkElement TabAt(int index) => (FrameworkElement)_strip.ItemContainerGenerator.ContainerFromIndex(index);
}
