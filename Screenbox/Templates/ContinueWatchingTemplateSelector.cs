using Screenbox.Core.Enums;
using Screenbox.Core.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Templates;

/// <summary>
/// Gives a video on the Continue watching shelf the wide tile its frame is composed for, and keeps a song on the common
/// tile, which is square enough not to crop its album art to a band.
/// </summary>
internal sealed partial class ContinueWatchingTemplateSelector : DataTemplateSelector
{
    /// <summary>Gets or sets the template used for video and anything else that is not music.</summary>
    public DataTemplate? VideoTemplate { get; set; }

    /// <summary>Gets or sets the template used for music.</summary>
    public DataTemplate? MusicTemplate { get; set; }

    /// <inheritdoc/>
    protected override DataTemplate? SelectTemplateCore(object item)
    {
        return item is MediaViewModel { MediaType: MediaPlaybackType.Music } ? MusicTemplate : VideoTemplate;
    }
}
