using CommunityToolkit.Mvvm.ComponentModel;
using Screenbox.Core.Playback;

namespace Screenbox.Core.Contexts;

public sealed partial class PlayerContext : ObservableRecipient
{
    [ObservableProperty]
    [NotifyPropertyChangedRecipients]
    public partial IMediaPlayer? MediaPlayer { get; set; }

    /// <summary>Gets or sets whether a clip is being written, which closing the app would cut short.</summary>
    public bool IsSavingClip { get; set; }
}
