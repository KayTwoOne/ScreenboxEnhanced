using System;
using System.Windows.Input;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Screenbox.Core.Enums;
using Screenbox.Core.Services;
using Screenbox.Core.ViewModels;
using Screenbox.Dialogs;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

// The User Control item template is documented at https://go.microsoft.com/fwlink/?LinkId=234236

namespace Screenbox.Controls;

public sealed partial class NotificationView : UserControl
{
    private NotificationViewModel ViewModel => (NotificationViewModel)DataContext;

    public NotificationView()
    {
        this.InitializeComponent();
        DataContext = Ioc.Default.GetRequiredService<NotificationViewModel>();
    }

    private ButtonBase? CreateActionButton(NotificationKind kind, string? actionContent, ICommand? actionCommand)
    {
        return kind switch
        {
            NotificationKind.MusicLibraryAccessDenied => new HyperlinkButton
            {
                Content = CreateContentWithTrailingIcon(Strings.Resources.OpenPrivacySettingsButtonText),
                NavigateUri = new Uri("ms-settings:privacy-musiclibrary"),
            },
            NotificationKind.PicturesLibraryAccessDenied => new HyperlinkButton
            {
                Content = CreateContentWithTrailingIcon(Strings.Resources.OpenPrivacySettingsButtonText),
                NavigateUri = new Uri("ms-settings:privacy-pictures"),
            },
            NotificationKind.VideosLibraryAccessDenied => new HyperlinkButton
            {
                Content = CreateContentWithTrailingIcon(Strings.Resources.OpenPrivacySettingsButtonText),
                NavigateUri = new Uri("ms-settings:privacy-videos"),
            },
            NotificationKind.FrameSaved or NotificationKind.ClipSaved => new HyperlinkButton
            {
                Content = CreateContentWithTrailingIcon(actionContent),
                Command = actionCommand,
            },
            NotificationKind.UpdateAvailable when actionCommand is not null => new Button
            {
                Content = Strings.Resources.UpdateDownload,
                Command = actionCommand,
            },
            NotificationKind.UpdateReady => new Button
            {
                Content = Strings.Resources.SettingsUpdatesInstall,
                Command = actionCommand,
            },
            NotificationKind.UpdateInstalled => new Button
            {
                Content = Strings.Resources.WhatsNew,
                Command = new AsyncRelayCommand(() => WhatsNewDialog.ShowNotesAsync()),
            },
            NotificationKind.UpdateAvailable => new HyperlinkButton
            {
                Content = CreateContentWithTrailingIcon(Strings.Resources.SettingsUpdatesOpenPage),
                NavigateUri = UpdateService.ReleasePage,
            },
            NotificationKind.ResumePosition => new Button
            {
                Content = Strings.Resources.GoToPosition(actionContent),
                Command = actionCommand,
            },
            NotificationKind.ItemHidden or NotificationKind.FolderWatched or NotificationKind.FolderUnwatched or NotificationKind.FolderOrderReset => new Button
            {
                Content = Strings.Resources.Undo,
                Command = actionCommand,
            },
            _ => null
        };
    }

    private string? GetDisplayTitle(NotificationKind kind, string? title, string? message, double? numericValue)
    {
        return kind switch
        {
            NotificationKind.None => title,
            NotificationKind.MusicLibraryAccessDenied => Strings.Resources.AccessDeniedMusicLibraryTitle,
            NotificationKind.PicturesLibraryAccessDenied => Strings.Resources.AccessDeniedPicturesLibraryTitle,
            NotificationKind.VideosLibraryAccessDenied => Strings.Resources.AccessDeniedVideosLibraryTitle,
            NotificationKind.InitializationFailed => Strings.Resources.FailedToInitializeNotificationTitle,
            NotificationKind.FileOpenFailed => Strings.Resources.FailedToOpenFilesNotificationTitle,
            NotificationKind.FolderAddFailed => Strings.Resources.FailedToAddFolderNotificationTitle,
            NotificationKind.MediaLoadFailed => Strings.Resources.FailedToLoadMediaNotificationTitle,
            NotificationKind.SubtitleLoadFailed => Strings.Resources.FailedToLoadSubtitleNotificationTitle,
            NotificationKind.FrameSaveFailed => Strings.Resources.FailedToSaveFrameNotificationTitle,
            NotificationKind.FrameSaved => Strings.Resources.FrameSavedNotificationTitle,
            NotificationKind.ClipSaved => Strings.Resources.ClipSavedNotificationTitle(PlayerControls.ClipTime(TimeSpan.FromSeconds(numericValue ?? 0))),
            NotificationKind.ClipSaveFailed => Strings.Resources.ClipSaveFailedNotificationTitle,
            NotificationKind.ClipCannotConvert => Strings.Resources.ClipCannotConvertNotificationTitle,
            NotificationKind.ClipOverSource => Strings.Resources.ClipSaveFailedNotificationTitle,
            NotificationKind.ClipTooLongForGif => Strings.Resources.ClipTooLongForGifNotificationTitle((int)(numericValue ?? 0)),
            NotificationKind.SubtitleAdded => Strings.Resources.SubtitleAddedNotificationTitle,
            NotificationKind.PlaylistCreated => Strings.Resources.PlaylistCreatedNotificationTitle(title ?? string.Empty),
            NotificationKind.PlaylistDeleted => Strings.Resources.PlaylistDeletedNotificationTitle(title ?? string.Empty),
            NotificationKind.PlaylistRenamed => Strings.Resources.PlaylistRenamedNotificationTitle(title ?? string.Empty),
            NotificationKind.PlaylistItemsAdded when numericValue is double count => Strings.Resources.PlaylistItemsAddedNotificationTitle(count, title ?? string.Empty),
            NotificationKind.ResumePosition => Strings.Resources.ResumePositionNotificationTitle,
            NotificationKind.UpdateAvailable => Strings.Resources.UpdateAvailableNotificationTitle(title ?? string.Empty),
            NotificationKind.UpdateReady => Strings.Resources.UpdateReadyTitle(title ?? string.Empty),
            NotificationKind.UpdateFailed => Strings.Resources.UpdateFailedNotificationTitle(title ?? string.Empty),
            NotificationKind.UpdateWaitsForClip => Strings.Resources.UpdateWaitsForClipNotificationTitle,
            NotificationKind.UpdateInstalled => Strings.Resources.UpdateInstalledNotificationTitle(title ?? string.Empty),
            NotificationKind.ItemHidden => Strings.Resources.ItemHiddenNotificationTitle(title ?? string.Empty),
            NotificationKind.FolderWatched => Strings.Resources.MarkedAsWatchedNotificationTitle(title ?? string.Empty),
            NotificationKind.FolderUnwatched => Strings.Resources.MarkedAsUnwatchedNotificationTitle(title ?? string.Empty),
            NotificationKind.FolderOrderReset => Strings.Resources.FolderOrderResetNotificationTitle,
            NotificationKind.ShowDefaultSet => Strings.Resources.ShowDefaultSetNotification(message ?? string.Empty, title ?? string.Empty),
            NotificationKind.ShowDefaultCleared => Strings.Resources.ShowDefaultClearedNotification(message ?? string.Empty, title ?? string.Empty),
            _ => null,
        };
    }

    private string? GetDisplayMessage(NotificationKind kind, string? message)
    {
        return kind switch
        {
            NotificationKind.None => message,
            NotificationKind.MusicLibraryAccessDenied => Strings.Resources.AccessDeniedMessage,
            NotificationKind.PicturesLibraryAccessDenied => Strings.Resources.AccessDeniedMessage,
            NotificationKind.VideosLibraryAccessDenied => Strings.Resources.AccessDeniedMessage,
            NotificationKind.InitializationFailed => message,
            NotificationKind.FileOpenFailed => message,
            NotificationKind.FolderAddFailed => message,
            NotificationKind.MediaLoadFailed => message,
            NotificationKind.SubtitleLoadFailed => message,
            NotificationKind.FrameSaveFailed => message,
            NotificationKind.ClipSaveFailed => message,
            NotificationKind.ClipCannotConvert => Strings.Resources.ClipCannotConvertNotificationMessage,
            NotificationKind.ClipOverSource => Strings.Resources.ClipOverSourceNotificationMessage,
            NotificationKind.ClipTooLongForGif => Strings.Resources.ClipTooLongForGifNotificationMessage,
            NotificationKind.SubtitleAdded => message,
            NotificationKind.UpdateReady => Strings.Resources.UpdateReadyMessage,
            NotificationKind.UpdateFailed => Strings.Resources.UpdateFailedNotificationMessage,
            NotificationKind.UpdateWaitsForClip => Strings.Resources.UpdateWaitsForClipNotificationMessage,
            _ => null,
        };
    }

    private InfoBarSeverity ConvertInfoBarSeverity(NotificationLevel level)
    {
        return level switch
        {
            NotificationLevel.Error => InfoBarSeverity.Error,
            NotificationLevel.Warning => InfoBarSeverity.Warning,
            NotificationLevel.Success => InfoBarSeverity.Success,
            _ => InfoBarSeverity.Informational
        };
    }

    private static StackPanel CreateContentWithTrailingIcon(string? text, string iconGlyph = "\uE8A7")
    {
        var textBlock = new TextBlock
        {
            Text = text ?? string.Empty,
        };

        var icon = new FontIcon
        {
            Margin = new Thickness(8, 1.95, 0, 0.9),
            Glyph = iconGlyph,
            FontSize = 12.0,
            MirroredWhenRightToLeft = true,
        };

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                textBlock,
                icon,
            },
        };

        return panel;
    }
}
