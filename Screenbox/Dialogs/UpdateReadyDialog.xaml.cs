using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Screenbox.Core.Helpers;
using Screenbox.Helpers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Screenbox.Dialogs;

/// <summary>Says that installing an update closes the app, and asks whether to do it now.</summary>
public sealed partial class UpdateReadyDialog : ContentDialog
{
    [DynamicWindowsRuntimeCast(typeof(FrameworkElement))]
    private UpdateReadyDialog(string version)
    {
        InitializeComponent();
        FlowDirection = GlobalizationHelper.GetFlowDirection();
        RequestedTheme = ((FrameworkElement)Window.Current.Content).RequestedTheme;
        Title = Strings.Resources.UpdateReadyTitle(version);
    }

    /// <summary>Returns whether to install now. False when another dialog is already open.</summary>
    public static async Task<bool> AskAsync(string version)
    {
        try
        {
            return await new UpdateReadyDialog(version).ShowAsync() is ContentDialogResult.Primary;
        }
        catch (Exception e)
        {
            DefaultLogging.CreateLogger<UpdateReadyDialog>().LogError(e, "Failed to ask about installing an update.");
            return false;
        }
    }
}
