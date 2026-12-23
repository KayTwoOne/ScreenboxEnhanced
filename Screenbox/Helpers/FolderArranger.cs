using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using CommunityToolkit.WinUI;
using Microsoft.Extensions.Logging;
using Screenbox.Controls;
using Screenbox.Core.ViewModels;
using Screenbox.Extensions;
using Windows.Devices.Input;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.Input;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Media.Imaging;
using CompositionTarget = Windows.UI.Xaml.Media.CompositionTarget;

namespace Screenbox.Helpers;

/// <summary>
/// Lets a show's parts be dragged into another order. Windows' own drag shows a flat picture that can neither lift nor
/// cast a shadow, so this moves the poster itself: it rises off the page, and the others glide out of its way.
/// </summary>
internal sealed partial class FolderArranger
{
    private const double DragDistance = 8;
    private const double EdgeBand = 72;
    private const double MaxScrollSpeed = 1100;
    private const float LiftScale = 1.04f;
    private const float LiftHeight = 6;
    private static readonly TimeSpan LiftTime = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan GlideTime = TimeSpan.FromMilliseconds(220);

    private readonly GridView _grid;
    private readonly Canvas _above;
    private readonly Border _outline;
    private readonly FolderViewPageViewModel _viewModel;
    private readonly ILogger _logger;
    private readonly Compositor _compositor = Window.Current.Compositor;
    private readonly CubicBezierEasingFunction _easing;
    private readonly HashSet<UIElement> _hiddenTiles = [];

    // What was pressed, until it is dragged or let go.
    private GridViewItem? _pressedTile;
    private Pointer? _pointer;
    private Point _pressedAt;
    private Point _pointerAt;

    // What is being dragged.
    private StorageItemViewModel? _folder;
    private IReadOnlyList<StorageItemViewModel> _before = [];
    private Grid? _lifted;
    private FrameworkElement? _poster;
    private UIElement? _shadow;
    private Point _grabbedAt;
    private Point _artOffset;
    private Size _artSize;
    private bool _hasMoved;
    private TimeSpan _lastFrame;

    /// <summary>Gets whether a folder is off the page. Its press is then neither a click nor a request for its menu.</summary>
    public bool IsActive => _folder is not null || _lifted is not null;

    /// <summary>Raised when a folder has been dropped in a new place.</summary>
    public event Action<StorageItemViewModel>? Arranged;

    /// <summary>Raised when a finger held a folder and let go without moving it, which asks for its menu.</summary>
    public event Action<GridViewItem>? HeldStill;

    /// <param name="grid">The page's tiles.</param>
    /// <param name="above">Drawn over the tiles. Holds the poster while it is off the page.</param>
    /// <param name="outline">Drawn behind the tiles. Shows where the poster will land.</param>
    /// <param name="viewModel">The page's folders.</param>
    /// <param name="logger">The page's log.</param>
    public FolderArranger(GridView grid, Canvas above, Border outline, FolderViewPageViewModel viewModel, ILogger logger)
    {
        _grid = grid;
        _above = above;
        _outline = outline;
        _viewModel = viewModel;
        _logger = logger;
        _easing = _compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0), new Vector2(0, 1));

        // Handled events too, because the tiles handle their own presses.
        grid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPressed), true);
        grid.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnMoved), true);
        grid.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(OnReleased), true);
        grid.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(OnLost), true);
        grid.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(OnLost), true);
        grid.AddHandler(UIElement.HoldingEvent, new HoldingEventHandler(OnHolding), true);
    }

    /// <summary>Runs a change to the folders' order and has each tile glide from where it was, or jump while motion is off.</summary>
    [DynamicWindowsRuntimeCast(typeof(GridViewItem))]
    public void Glide(Action change)
    {
        if (!MotionHelper.IsMotionAllowed)
        {
            WithoutTransitions(change);
            return;
        }

        Dictionary<object, Point> before = [];
        foreach ((GridViewItem tile, _) in Tiles()) before[tile.Content] = PlaceOf(tile);
        WithoutTransitions(change);

        foreach ((GridViewItem tile, _) in Tiles())
        {
            if (tile.Content == _folder || !before.TryGetValue(tile.Content, out Point from)) continue;
            Point to = PlaceOf(tile);
            var delta = new Vector3((float)(from.X - to.X), (float)(from.Y - to.Y), 0);
            if (delta == Vector3.Zero) continue;

            // On from wherever the last glide had got to, so that a quick drag never makes a tile jump.
            Visual visual = ElementCompositionPreview.GetElementVisual(tile);
            ElementCompositionPreview.SetIsTranslationEnabled(tile, true);
            Vector3KeyFrameAnimation glide = _compositor.CreateVector3KeyFrameAnimation();
            glide.SetVector3Parameter("delta", delta);
            glide.InsertExpressionKeyFrame(0, "this.StartingValue + delta");
            glide.InsertKeyFrame(1, Vector3.Zero, _easing);
            glide.Duration = GlideTime;
            visual.StartAnimation("Translation", glide);
        }
    }

    /// <summary>Puts everything back at once, for when the page is left in the middle of a drag.</summary>
    public void Stop()
    {
        _pressedTile = null;
        if (_folder is null)
        {
            CleanUp();
            return;
        }

        _viewModel.ShowOrder(_before);
        _folder = null;
        Unhook();
        CleanUp();
        _viewModel.IsHeld = false;
    }

    /// <summary>The grid's own move and add animations would run on top of the glide.</summary>
    private void WithoutTransitions(Action change)
    {
        TransitionCollection? transitions = _grid.ItemContainerTransitions;
        _grid.ItemContainerTransitions = null;
        change();
        _grid.UpdateLayout();
        _grid.ItemContainerTransitions = transitions;
    }

    [DynamicWindowsRuntimeCast(typeof(ItemsWrapGrid))]
    [DynamicWindowsRuntimeCast(typeof(GridViewItem))]
    private IEnumerable<(GridViewItem Tile, int Index)> Tiles()
    {
        if (_grid.ItemsPanelRoot is not ItemsWrapGrid { FirstCacheIndex: >= 0 } panel) yield break;
        for (int i = panel.FirstCacheIndex; i <= panel.LastCacheIndex; i++)
        {
            if (_grid.ContainerFromIndex(i) is GridViewItem { Content: not null } tile) yield return (tile, i);
        }
    }

    private Point PlaceOf(UIElement element) => element.TransformToVisual(_above).TransformPoint(new Point(0, 0));

    [DynamicWindowsRuntimeCast(typeof(DependencyObject))]
    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (IsActive || _pressedTile is not null) return;
        PointerPoint point = e.GetCurrentPoint(_above);
        if (e.KeyModifiers != VirtualKeyModifiers.None || !_viewModel.CanArrange || !point.Properties.IsLeftButtonPressed) return;
        if ((e.OriginalSource as DependencyObject)?.FindAscendantOrSelf<GridViewItem>() is not { Content: StorageItemViewModel { IsFolder: true } } tile) return;

        _pressedTile = tile;
        _pointer = e.Pointer;
        _pressedAt = _pointerAt = point.Position;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_pointer?.PointerId != e.Pointer.PointerId) return;
        _pointerAt = e.GetCurrentPoint(_above).Position;
        bool isFar = Math.Abs(_pointerAt.X - _pressedAt.X) + Math.Abs(_pointerAt.Y - _pressedAt.Y) >= DragDistance;
        if (_folder is not null)
        {
            e.Handled = true;
            _hasMoved |= isFar;
            // Not before the picture is taken: moving the folder makes its tile again.
            if (_hasMoved && _lifted is not null) Follow();
        }
        else if (_pressedTile is { } tile && isFar && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse)
        {
            _hasMoved = true;
            Start(tile);
        }
    }

    /// <summary>A finger or a pen scrolls the page, so it has to rest on the poster first.</summary>
    private void OnHolding(object sender, HoldingRoutedEventArgs e)
    {
        if (e.HoldingState != HoldingState.Started || _pressedTile is not { } tile || _folder is not null) return;
        _hasMoved = false;
        Start(tile);
    }

    private void OnReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_pointer?.PointerId != e.Pointer.PointerId) return;
        GridViewItem? tile = _pressedTile;
        bool wasStill = _folder is not null && !_hasMoved;
        // Let go before the picture was ready, the folder has not moved yet.
        if (_hasMoved) Follow();
        End(isKept: _hasMoved);
        if (!wasStill || tile is null) return;

        // At once, because no menu opens while a folder is off the page.
        CleanUp();
        HeldStill?.Invoke(tile);
    }

    private void OnLost(object sender, PointerRoutedEventArgs e)
    {
        // The tile loses the pointer when a drag starts, which is not the end of it.
        if (_pointer?.PointerId != e.Pointer.PointerId || (_folder is not null && _grid.PointerCaptures?.Count > 0)) return;
        End(isKept: false);
    }

    private void OnAcceleratorKey(CoreDispatcher sender, AcceleratorKeyEventArgs e)
    {
        if (e.VirtualKey != VirtualKey.Escape || e.EventType != CoreAcceleratorKeyEventType.KeyDown) return;
        e.Handled = true;
        End(isKept: false);
    }

    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private async void Start(GridViewItem tile)
    {
        // async void: an exception escaping here would end the app.
        try
        {
            if (!_viewModel.CanArrange || _pointer is null) return;
            if (tile.FindDescendant<CommonGridViewItem>()?.Art is not FrameworkElement art) return;

            // The pressed tile holds the pointer, and only one element can. Letting go also keeps the press from being a click.
            Pointer pointer = _pointer;
            tile.ReleasePointerCapture(pointer);
            if (!_grid.CapturePointer(pointer)) return;
            _pointer = pointer;
            _pressedTile = tile;

            // Stops the finger from scrolling the page as well.
            tile.CancelDirectManipulations();
            var folder = (StorageItemViewModel)tile.Content;
            _folder = folder;
            _before = _viewModel.Folders;
            _viewModel.IsHeld = true;
            Window.Current.CoreWindow.Dispatcher.AcceleratorKeyActivated += OnAcceleratorKey;

            Point artAt = PlaceOf(art);
            Point tileAt = PlaceOf(tile);
            _artOffset = new Point(artAt.X - tileAt.X, artAt.Y - tileAt.Y);
            _artSize = new Size(art.ActualWidth, art.ActualHeight);
            _grabbedAt = new Point(_pressedAt.X - artAt.X, _pressedAt.Y - artAt.Y);

            // A picture, because the tile itself is made again each time its place in the list changes.
            var picture = new RenderTargetBitmap();
            await picture.RenderAsync(art);
            if (_folder != folder) return;

            Lift(picture);
            HideTile(tile);
            _grid.ContainerContentChanging += OnTileChanging;
            _outline.Width = _artSize.Width;
            _outline.Height = _artSize.Height;
            _outline.TranslationTransition = null;
            _outline.Translation = ToVector(artAt);
            _outline.Visibility = Visibility.Visible;
            _lastFrame = default;
            CompositionTarget.Rendering += OnFrame;
            if (_hasMoved) Follow();
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to start moving a show's part.");
            Stop();
        }
    }

    private void Lift(ImageSource picture)
    {
        var shadow = new Border { Width = _artSize.Width, Height = _artSize.Height };
        ShadowExtensions.AddShadow(shadow, blurRadius: 30, offsetY: 16, opacity: 0.34f);
        var poster = new Grid
        {
            Width = _artSize.Width,
            Height = _artSize.Height,
            FlowDirection = FlowDirection.LeftToRight,
            Children = { shadow, new Image { Source = picture, Stretch = Stretch.Fill } }
        };
        _shadow = shadow;
        _poster = poster;
        _lifted = new Grid { Children = { poster }, Translation = ToVector(LiftedAt()) };
        _above.Children.Add(_lifted);
        if (!MotionHelper.IsMotionAllowed) return;

        ElementCompositionPreview.SetIsTranslationEnabled(poster, true);
        ElementCompositionPreview.GetElementVisual(poster).CenterPoint = new Vector3(_artSize.ToVector2() / 2, 0);
        Animate(poster, "Scale", new Vector3(LiftScale, LiftScale, 1), LiftTime);
        Animate(poster, "Translation", new Vector3(0, -LiftHeight, 0), LiftTime);
        Fade(shadow, 0, 1);
    }

    private void Animate(UIElement element, string property, Vector3 to, TimeSpan time)
    {
        Vector3KeyFrameAnimation animation = _compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(1, to, _easing);
        animation.Duration = time;
        ElementCompositionPreview.GetElementVisual(element).StartAnimation(property, animation);
    }

    private void Fade(UIElement element, float from, float to)
    {
        ScalarKeyFrameAnimation animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0, from);
        animation.InsertKeyFrame(1, to, _easing);
        animation.Duration = LiftTime;
        ElementCompositionPreview.GetElementVisual(element).StartAnimation("Opacity", animation);
    }

    private Point LiftedAt() => new(_pointerAt.X - _grabbedAt.X, _pointerAt.Y - _grabbedAt.Y);

    private static Vector3 ToVector(Point point) => new((float)point.X, (float)point.Y, 0);

    private void Follow()
    {
        if (_folder is null) return;
        Point at = LiftedAt();
        if (_lifted is not null) _lifted.Translation = ToVector(at);

        // The folder goes to whichever place its poster is nearest. That place is then its own, so it does not flicker.
        int count = _before.Count, nearest = -1;
        double best = double.MaxValue;
        foreach ((GridViewItem tile, int index) in Tiles())
        {
            if (index >= count) break;
            Point place = PlaceOf(tile);
            double x = place.X + _artOffset.X - at.X, y = place.Y + _artOffset.Y - at.Y, distance = (x * x) + (y * y);
            if (distance >= best) continue;
            best = distance;
            nearest = index;
        }

        if (nearest < 0 || nearest == _viewModel.Items.IndexOf(_folder)) return;
        Glide(() => _viewModel.MoveFolder(_folder, nearest));
        ShowOutline(glides: true);
    }

    private void ShowOutline(bool glides)
    {
        if (_folder is null || GetArtPlace(_folder) is not { } place) return;
        _outline.TranslationTransition = glides && MotionHelper.IsMotionAllowed ? new Vector3Transition { Duration = GlideTime } : null;
        _outline.Translation = ToVector(place);
    }

    [DynamicWindowsRuntimeCast(typeof(GridViewItem))]
    private Point? GetArtPlace(StorageItemViewModel folder)
    {
        if (_grid.ContainerFromItem(folder) is not GridViewItem tile) return null;
        Point place = PlaceOf(tile);
        return new Point(place.X + _artOffset.X, place.Y + _artOffset.Y);
    }

    /// <summary>Scrolls while the poster is held near the top or the bottom, faster the nearer it is.</summary>
    [DynamicWindowsRuntimeCast(typeof(RenderingEventArgs))]
    private void OnFrame(object? sender, object e)
    {
        if (!_hasMoved || e is not RenderingEventArgs frame || _grid.FindDescendant<ScrollViewer>() is not { } viewer) return;
        TimeSpan passed = _lastFrame == default ? TimeSpan.Zero : frame.RenderingTime - _lastFrame;
        _lastFrame = frame.RenderingTime;

        double y = _above.TransformToVisual(viewer).TransformPoint(_pointerAt).Y;
        double push = y < EdgeBand ? (y - EdgeBand) / EdgeBand
            : y > viewer.ViewportHeight - EdgeBand ? (y - viewer.ViewportHeight + EdgeBand) / EdgeBand : 0;
        double offset = Math.Clamp(viewer.VerticalOffset + (Math.Clamp(push, -1, 1) * MaxScrollSpeed * passed.TotalSeconds), 0, viewer.ScrollableHeight);
        if (push == 0 || Math.Abs(offset - viewer.VerticalOffset) < 0.1) return;
        viewer.ChangeView(null, offset, null, true);
        _grid.UpdateLayout();
        ShowOutline(glides: false);
        Follow();
    }

    /// <summary>The dragged folder's tile stays empty, whichever container it is given.</summary>
    private void OnTileChanging(ListViewBase sender, ContainerContentChangingEventArgs e)
    {
        if (!e.InRecycleQueue && e.Item == _folder) HideTile(e.ItemContainer);
        else if (_hiddenTiles.Remove(e.ItemContainer)) e.ItemContainer.Opacity = 1;
    }

    private void HideTile(UIElement tile)
    {
        tile.OpacityTransition = null;
        tile.Opacity = 0;
        _hiddenTiles.Add(tile);
    }

    private async void End(bool isKept)
    {
        // async void: an exception escaping here would end the app.
        try
        {
            _pressedTile = null;
            _pointer = null;
            if (_folder is not { } folder) return;

            Unhook();
            if (!isKept) Glide(() => _viewModel.ShowOrder(_before));
            _folder = null;
            _ = LandAsync(folder);

            if (!_before.SequenceEqual(_viewModel.Folders))
            {
                IReadOnlyList<StorageItemViewModel> before = _before;
                if (await _viewModel.SaveOrderAsync()) Arranged?.Invoke(folder);
                else Glide(() => _viewModel.ShowOrder(before));
            }

            _viewModel.IsHeld = false;
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to finish moving a show's part.");
            Stop();
        }
    }

    /// <summary>Stops following the pointer. What is on the page stays as it is.</summary>
    private void Unhook()
    {
        Window.Current.CoreWindow.Dispatcher.AcceleratorKeyActivated -= OnAcceleratorKey;
        CompositionTarget.Rendering -= OnFrame;
        _pointer = null;
        _grid.ReleasePointerCaptures();
    }

    /// <summary>Sets the poster down in its place, then shows the tile under it.</summary>
    private async Task LandAsync(StorageItemViewModel folder)
    {
        try
        {
            if (_lifted is { } lifted && _poster is { } poster && _shadow is { } shadow && MotionHelper.IsMotionAllowed && GetArtPlace(folder) is { } place)
            {
                ElementCompositionPreview.SetIsTranslationEnabled(lifted, true);
                Animate(lifted, "Translation", ToVector(place), GlideTime);
                Animate(poster, "Scale", Vector3.One, GlideTime);
                Animate(poster, "Translation", Vector3.Zero, GlideTime);
                Fade(shadow, 1, 0);
                await Task.Delay(GlideTime);

                // The name fades back in while the poster still covers the tile's own.
                foreach (UIElement tile in _hiddenTiles)
                {
                    tile.OpacityTransition = new ScalarTransition { Duration = LiftTime };
                    tile.Opacity = 1;
                }

                await Task.Delay(LiftTime);
            }
        }
        finally
        {
            CleanUp();
        }
    }

    private void CleanUp()
    {
        _grid.ContainerContentChanging -= OnTileChanging;
        foreach (UIElement tile in _hiddenTiles)
        {
            tile.OpacityTransition = null;
            tile.Opacity = 1;
        }

        _hiddenTiles.Clear();
        _above.Children.Clear();
        _lifted = null;
        _poster = null;
        _shadow = null;
        _outline.Visibility = Visibility.Collapsed;
    }
}
