using System;
using CommunityToolkit.WinUI;
using Screenbox.Core.Helpers;
using Screenbox.Helpers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using WinRT;

namespace Screenbox.Controls;

/// <summary>
/// The two arrows beside a shelf's heading, which stand in for its scroll bar. They hide while every tile fits, and each
/// dims at its own end of the shelf.
/// </summary>
public sealed partial class ShelfArrows : UserControl
{
    private ListViewBase? _shelf;
    private ScrollViewer? _scrollViewer;

    /// <summary>Where the shelf is gliding to, so that a second press goes on from there and not from halfway.</summary>
    private double? _target;

    /// <summary>
    /// Pans the shelf when the app may animate but Windows' own animations are off, where ChangeView always jumps.
    /// </summary>
    private readonly ValueTween _pan;

    private string _heading = string.Empty;

    /// <summary>Gets or sets the shelf these move. Its tiles must all be the same width.</summary>
    public ListViewBase? Shelf
    {
        get => _shelf;
        set
        {
            if (value is null || _shelf is not null) return;
            _shelf = value;
            // A shelf that starts collapsed has no scroll viewer until it is shown, so wait for its first tile.
            value.ContainerContentChanging += Shelf_OnContainerContentChanging;
        }
    }

    /// <summary>Gets or sets the shelf's heading, which the arrows' names mention.</summary>
    public string Heading
    {
        get => _heading;
        set
        {
            _heading = value;
            SetName(PreviousButton, Strings.Resources.ShelfPrevious(value));
            SetName(NextButton, Strings.Resources.ShelfNext(value));
        }
    }

    public ShelfArrows()
    {
        InitializeComponent();
        _pan = new ValueTween(offset => _scrollViewer?.ChangeView(offset, null, null, true), 350);
    }

    private static void SetName(Button button, string name)
    {
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
    }

    private void Shelf_OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (sender.FindDescendant<ScrollViewer>() is not { } scrollViewer) return;
        sender.ContainerContentChanging -= Shelf_OnContainerContentChanging;
        _scrollViewer = scrollViewer;
        scrollViewer.ViewChanged += ScrollViewer_OnViewChanged;
        // Changes with the window's width and with the number of tiles.
        scrollViewer.RegisterPropertyChangedCallback(ScrollViewer.ScrollableWidthProperty, (_, _) => Update());
        Update();
    }

    private void ScrollViewer_OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (!e.IsIntermediate && !_pan.IsMoving) _target = null;
        Update();
    }

    private void Update()
    {
        if (_scrollViewer is not { } scrollViewer) return;

        Visibility = scrollViewer.ScrollableWidth > 1 ? Visibility.Visible : Visibility.Collapsed;
        bool canGoBack = scrollViewer.HorizontalOffset > 1;
        bool canGoOn = scrollViewer.HorizontalOffset < scrollViewer.ScrollableWidth - 1;

        // Dimming the arrow that has the focus would throw the focus elsewhere on the page, so the other one takes it.
        bool isLeavingPrevious = !canGoBack && PreviousButton.FocusState != FocusState.Unfocused;
        bool isLeavingNext = !canGoOn && NextButton.FocusState != FocusState.Unfocused;
        if (canGoBack) PreviousButton.IsEnabled = true;
        if (canGoOn) NextButton.IsEnabled = true;
        if (isLeavingPrevious && canGoOn) NextButton.Focus(PreviousButton.FocusState);
        if (isLeavingNext && canGoBack) PreviousButton.Focus(NextButton.FocusState);
        PreviousButton.IsEnabled = canGoBack;
        NextButton.IsEnabled = canGoOn;
    }

    private void PreviousButton_OnClick(object sender, RoutedEventArgs e) => Move(false);

    private void NextButton_OnClick(object sender, RoutedEventArgs e) => Move(true);

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private void Move(bool isForward)
    {
        if (_shelf is null || _scrollViewer is not { } scrollViewer
            || _shelf.ItemsPanelRoot is not { Children.Count: > 0 } panel
            || panel.Children[0] is not FrameworkElement tile) return;

        double step = tile.ActualWidth + tile.Margin.Left + tile.Margin.Right;
        double room = scrollViewer.ViewportWidth - _shelf.Padding.Left + tile.Margin.Right;
        double target = ShelfPaging.GetTarget(_target ?? scrollViewer.HorizontalOffset, step, room, isForward);
        target = Math.Min(target, scrollViewer.ScrollableWidth);
        if (MotionHelper.IsMotionAllowed && !AppearanceResources.WindowsAllowsMotion)
        {
            _pan.MoveTo(scrollViewer.HorizontalOffset, false);
            _target = target;
            _pan.MoveTo(target, true);
            return;
        }

        _target = scrollViewer.ChangeView(target, null, null, !MotionHelper.IsMotionAllowed) ? target : null;
    }
}
