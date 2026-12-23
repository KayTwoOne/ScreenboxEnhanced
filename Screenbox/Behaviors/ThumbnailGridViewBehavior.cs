using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Xaml.Interactivity;
using Screenbox.Core.Services;
using Screenbox.Core.ViewModels;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Behaviors;

internal sealed partial class ThumbnailGridViewBehavior : Behavior<GridView>
{
    private readonly IMediaThumbnailService _thumbnailService = Ioc.Default.GetRequiredService<IMediaThumbnailService>();

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.ContainerContentChanging += OnContainerContentChanging;
    }

    protected override void OnDetaching()
    {
        base.OnDetaching();
        AssociatedObject.ContainerContentChanging -= OnContainerContentChanging;
    }

    private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        // Raised for a tile leaving the screen as well, which needs nothing.
        if (args.Phase == 0 && !args.InRecycleQueue) LoadItem(args, isLaidOut: false);
    }

    private async void LoadItem(ContainerContentChangingEventArgs args, bool isLaidOut)
    {
        switch (args.Item)
        {
            case MediaViewModel { Thumbnail: null } or StorageItemViewModel { IsFolder: true } when !isLaidOut:
                // Asking Windows and the database would hold up the frame. A tile scrolled past before its turn never asks.
                args.RegisterUpdateCallback((_, later) => LoadItem(later, isLaidOut: true));
                break;
            case AlbumViewModel album:
                await album.LoadAlbumArtAsync(_thumbnailService);
                break;
            case MediaViewModel media:
                await media.LoadThumbnailAsync(_thumbnailService);
                media.RefreshWatchState(Ioc.Default.GetRequiredService<IWatchStateService>());
                break;
            case IMediaContainer container:
                await container.Media.LoadThumbnailAsync(_thumbnailService);
                container.Media.RefreshWatchState(Ioc.Default.GetRequiredService<IWatchStateService>());
                break;
            case PlaylistViewModel playlist:
                await playlist.LoadThumbnailAsync();
                break;
            case StorageItemViewModel storageItem:
                // Not awaited first: counting a folder Windows can't query is slow, and must not hold up its artwork.
                Task caption = storageItem.UpdateCaptionAsync();
                if (storageItem.IsFile) await caption;
                if (storageItem.Media != null)
                {
                    await storageItem.Media.LoadThumbnailAsync(_thumbnailService);
                    storageItem.Media.RefreshWatchState(Ioc.Default.GetRequiredService<IWatchStateService>());
                    await storageItem.LoadProgressDetailsAsync();
                }
                await storageItem.LoadArtworkAsync();
                await storageItem.LoadFolderStatsAsync();
                await caption;
                break;
        }
    }
}
