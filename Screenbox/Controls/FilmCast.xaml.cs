using Screenbox.Core.Enums;
using Screenbox.Core.ViewModels;
using Screenbox.Helpers;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Controls;

/// <summary>A film's cast in one list, biggest parts first, within a page that scrolls. A season's is a <see cref="CastView"/>.</summary>
public sealed partial class FilmCast : UserControl
{
    /// <summary>Gets the page whose cast this is. Set once, before the view loads.</summary>
    public TitlePageViewModel ViewModel { get; }

    /// <summary>Sets the colour behind each person, for a page with artwork under them.</summary>
    internal Color PlateColor { set => Plate.Color = value; }

    public FilmCast(TitlePageViewModel viewModel)
    {
        ViewModel = viewModel;
        this.InitializeComponent();
    }

    private Visibility ShowWhen(CastState state, int wanted) => (int)state == wanted ? Visibility.Visible : Visibility.Collapsed;

    private bool IsLoading(CastState state) => state == CastState.Loading;

    private bool? IsJapanese(VoiceLanguage voice) => voice == VoiceLanguage.Japanese;

    private bool? IsEnglish(VoiceLanguage voice) => voice == VoiceLanguage.English;

    private string GetCount(CastState state, int count, VoiceLanguage voice) =>
        state != CastState.Loaded ? string.Empty
        : voice == VoiceLanguage.None ? Strings.Resources.FilmPeople(count) : Strings.Resources.CastVoices(count);

    private string GetEveryoneLabel(bool showsEveryone, int count) =>
        showsEveryone ? Strings.Resources.ShowFewer : Strings.Resources.ShowAllCount(count);

    private Visibility GetEveryoneVisibility(CastState state, int count) =>
        state == CastState.Loaded && count > TitlePageViewModel.FirstPeople ? Visibility.Visible : Visibility.Collapsed;

    private void Voice_OnChecked(object sender, RoutedEventArgs e)
    {
        VoiceLanguage voice = ReferenceEquals(sender, EnglishButton) ? VoiceLanguage.English : VoiceLanguage.Japanese;
        if (voice == ViewModel.Voice) return;
        ViewModel.ChooseVoiceCommand.Execute(voice);
        AnnouncementHelper.Announce(this, GetCount(ViewModel.CastState, ViewModel.ShownCount, voice));
    }

    private void EveryoneButton_OnClick(object sender, RoutedEventArgs e)
    {
        ViewModel.ToggleEveryoneCommand.Execute(null);

        // Closing a long list would otherwise leave the button, which has the focus, above the window.
        UpdateLayout();
        EveryoneButton.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
    }
}
