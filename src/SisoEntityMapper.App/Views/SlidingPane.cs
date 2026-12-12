using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Slides a side pane in from the right and back out: its slot (<c>host</c>) widens or narrows, so the sheet beside it
/// follows, while the pane's content slides and fades, ~220 ms easing out. No motion when Windows animations are off.
/// Closed, the slot collapses, so the pane leaves the tab order.
/// </summary>
public sealed class SlidingPane
{
    private static readonly Duration s_slide = new(TimeSpan.FromMilliseconds(220));
    private static readonly Duration s_fade = new(TimeSpan.FromMilliseconds(160));
    private static readonly IEasingFunction s_ease = new CubicEase { EasingMode = EasingMode.EaseOut };

    /// <summary>How far the content travels while it slides.</summary>
    private const double SlideOffset = 48;

    private readonly FrameworkElement _host;
    private readonly FrameworkElement _content;
    private readonly double _width;
    private readonly TranslateTransform _slide = new();
    private bool _isOpen;

    /// <param name="host">The pane's slot beside the sheet: clips the content and animates its width (start it at 0, collapsed).</param>
    /// <param name="content">The pane itself, at its full width inside the slot.</param>
    /// <param name="width">The pane's open width.</param>
    public SlidingPane(FrameworkElement host, FrameworkElement content, double width)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(content);
        _host = host;
        _content = content;
        _width = width;
        _content.RenderTransform = _slide;
        _host.ClipToBounds = true;
    }

    /// <summary>Opens or closes the pane; animated unless <paramref name="animate"/> is false or Windows animations are off.</summary>
    public void Show(bool open, bool animate = true)
    {
        _isOpen = open;
        if (open)
        {
            _host.Visibility = Visibility.Visible;
        }

        double width = open ? _width : 0;
        double offset = open ? 0 : SlideOffset;
        double opacity = open ? 1 : 0;
        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            _host.BeginAnimation(FrameworkElement.WidthProperty, null);
            _slide.BeginAnimation(TranslateTransform.XProperty, null);
            _content.BeginAnimation(UIElement.OpacityProperty, null);
            _host.Width = width;
            _slide.X = offset;
            _content.Opacity = opacity;
            _host.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        var resize = new DoubleAnimation(width, s_slide) { EasingFunction = s_ease };
        if (!open)
        {
            resize.Completed += (_, _) =>
            {
                if (!_isOpen)
                {
                    _host.Visibility = Visibility.Collapsed;
                }
            };
        }

        _host.BeginAnimation(FrameworkElement.WidthProperty, resize);
        _slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(offset, s_slide) { EasingFunction = s_ease });
        _content.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, s_fade));
    }
}
