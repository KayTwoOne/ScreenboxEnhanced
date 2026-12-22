using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.DependencyInjection;
using Screenbox.Core.Enums;
using Screenbox.Core.Models;
using Screenbox.Core.ViewModels;
using Screenbox.Helpers;
using Screenbox.Pages;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Screenbox.Controls;

/// <summary>Everyone in a season: a portrait, a name and a part, in groups by the size of the part.</summary>
public sealed partial class CastView : UserControl
{
    internal CommonViewModel Common { get; } = Ioc.Default.GetRequiredService<CommonViewModel>();

    /// <summary>Gets the page whose cast this is. Set once, before the view loads.</summary>
    public TitlePageViewModel ViewModel { get; }

    /// <summary>Gets what scrolls, which the page's artwork follows.</summary>
    internal ScrollViewer ScrollViewer => Viewer;

    /// <summary>Sets the colour behind each person, for a page with artwork under them.</summary>
    internal Color PlateColor { set => Plate.Color = value; }

    public CastView(TitlePageViewModel viewModel)
    {
        ViewModel = viewModel;
        this.InitializeComponent();
    }

    public static ImageSource? GetPhoto(string? url) =>
        url is null ? null : new BitmapImage(new Uri(url)) { DecodePixelType = DecodePixelType.Logical, DecodePixelWidth = 56 };

    /// <summary>The character, with what sets this person apart from another in the same part, or a guest's episodes.</summary>
    public static string GetPart(CastCredit credit) =>
        string.Join(", ", new[] { credit.Character, credit.Note, credit.Episodes > 0 ? Strings.Resources.EpisodesCount(credit.Episodes) : null }
            .Where(text => !string.IsNullOrEmpty(text)));

    public static string GetGroupName(CastRole role, IReadOnlyList<CastEntry> entries) => role switch
    {
        CastRole.Main when entries.Count > 0 && entries[0].Credit.Voice == VoiceLanguage.None => Strings.Resources.CastMain,
        CastRole.Main => Strings.Resources.CastMainParts,
        CastRole.Supporting => Strings.Resources.CastSupportingParts,
        CastRole.Smaller => Strings.Resources.CastSmallerParts,
        _ => Strings.Resources.CastGuests
    };

    public static string GetGroupLabel(CastRole role, IReadOnlyList<CastEntry> entries, bool isCollapsed) => isCollapsed
        ? Strings.Resources.CategoryHeaderCollapsed(GetGroupName(role, entries), entries.Count.ToString())
        : Strings.Resources.CategoryHeaderExpanded(GetGroupName(role, entries), entries.Count.ToString());

    public static Visibility ShowWhenAny(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility ShowUnless(bool isCollapsed) => isCollapsed ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Keeps the focus ring round the people, clear of the poster beside them.</summary>
    private Thickness GetFocusMargin(Thickness padding) => new(Math.Max(0, padding.Left - 12), 2, Math.Max(0, padding.Right - 12), 2);

    private bool IsLoading(CastState state) => state == CastState.Loading;

    private Visibility ShowWhenLoaded(CastState state) => state == CastState.Loaded ? Visibility.Visible : Visibility.Collapsed;

    private Visibility ShowWhenFailed(CastState state) => state == CastState.Failed ? Visibility.Visible : Visibility.Collapsed;

    private bool? IsJapanese(VoiceLanguage voice) => voice == VoiceLanguage.Japanese;

    private bool? IsEnglish(VoiceLanguage voice) => voice == VoiceLanguage.English;

    private string GetCount(int count, VoiceLanguage voice) =>
        voice == VoiceLanguage.None ? Strings.Resources.CastPeople(count) : Strings.Resources.CastVoices(count);

    private string GetMissing(int count, VoiceLanguage voice) =>
        voice == VoiceLanguage.English ? Strings.Resources.CastNoEnglish(count) : Strings.Resources.CastNoJapanese(count);

    private void Voice_OnChecked(object sender, RoutedEventArgs e)
    {
        VoiceLanguage voice = ReferenceEquals(sender, EnglishButton) ? VoiceLanguage.English : VoiceLanguage.Japanese;
        if (voice == ViewModel.Voice) return;
        ViewModel.ChooseVoiceCommand.Execute(voice);
        AnnouncementHelper.Announce(this, GetCount(ViewModel.ShownCount, voice));
    }

    private void Group_OnClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is CastGroup group) ViewModel.ToggleGroup(group);
    }
}
