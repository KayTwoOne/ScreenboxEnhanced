using CommunityToolkit.WinUI;
using Microsoft.Xaml.Interactivity;
using Windows.System;
using Windows.UI.Input;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Screenbox.Behaviors;

/// <summary>
/// Lets the mouse wheel scroll the page when the pointer is over a horizontal shelf. A list that only scrolls sideways
/// turns the wheel into sideways scrolling, so a page made mostly of shelves would stop moving under the pointer.
/// Shift with the wheel, and a tilting wheel, still move the shelf.
/// </summary>
internal sealed partial class ShelfWheelBehavior : Behavior<ListViewBase>
{
    private Panel? _itemsPanel;

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.ContainerContentChanging += OnContainerContentChanging;
    }

    protected override void OnDetaching()
    {
        base.OnDetaching();
        AssociatedObject.ContainerContentChanging -= OnContainerContentChanging;
        if (_itemsPanel is not null)
        {
            _itemsPanel.PointerWheelChanged -= OnPointerWheelChanged;
        }
    }

    /// <summary>
    /// Waits for the first item, because a shelf that starts collapsed has no items panel until it is shown. The handler
    /// has to be on the panel: by the time the event reaches the list, its scroll viewer has already acted on it.
    /// </summary>
    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (sender.ItemsPanelRoot is not { } panel) return;
        sender.ContainerContentChanging -= OnContainerContentChanging;
        _itemsPanel = panel;
        panel.PointerWheelChanged += OnPointerWheelChanged;
    }

    private void OnPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(VirtualKeyModifiers.Shift)) return;

        PointerPointProperties properties = e.GetCurrentPoint(null).Properties;
        if (properties.IsHorizontalMouseWheel) return;

        // With nothing to scroll on the page, the wheel may as well keep moving the shelf.
        if (AssociatedObject.FindAscendant<ScrollViewer>() is not { ScrollableHeight: > 0 } page) return;

        page.ChangeView(null, page.VerticalOffset - properties.MouseWheelDelta, null, true);
        e.Handled = true;
    }
}
