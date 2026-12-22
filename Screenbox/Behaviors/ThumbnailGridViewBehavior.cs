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
        if (args.Phase == 0) LoadItem(args, isLaidOut: false);
    }

    private async void LoadItem(ContainerContentChangingEventArgs args, bool isLaidOut)
    {
        switch (args.Item)
        {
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
            case StorageItemViewModel { IsFolder: true } when !isLaidOut:
                // Asking Windows and the database about each folder would hold up the first frame.
                args.RegisterUpdateCallback((_, later) => LoadItem(later, isLaidOut: true));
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
