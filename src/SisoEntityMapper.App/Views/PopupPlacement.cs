using System.Windows;
using System.Windows.Controls.Primitives;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Popup positions that ignore Windows' menu drop alignment: Bottom and Relative line a popup up with the button's right
/// edge on systems set up for touch or pen (right-handed), which pushes a wide panel off to the left.
/// </summary>
public static class PopupPlacement
{
    /// <summary>Just below the target, left edges aligned, 6 px gap.</summary>
    public static CustomPopupPlacementCallback BelowLeft { get; } = (_, targetSize, _) =>
        [new CustomPopupPlacement(new Point(0, targetSize.Height + 6), PopupPrimaryAxis.Horizontal)];
}
