using System;
using System.Collections.Generic;

namespace Screenbox.Setup;

internal enum Stage { Start, Same, Ask, Run, Done, Refused, Newer, Failed, Blocked }

internal enum StepState { Done, Now, Waiting }

internal enum Command { Certificate, Install, Cancel, Close, Open }

/// <summary>What one state shows. The last button is the main one unless <see cref="HasMain"/> is false.</summary>
internal sealed class Page
{
    public (StepState State, string Text)[] Steps = [];
    public string[] Text = [];
    public (Command Command, string Text)[] Buttons = [];
    public bool HasMain = true;
    public bool HasProgress;
}

/// <summary>Which state to show and its words. Touches nothing on this PC, so it can be tested.</summary>
internal static class Pages
{
    private const string Kept = "your library and settings stay";

    public static Stage Choose(Version? installed, Version package) =>
        installed is null || installed < package ? Stage.Start : installed == package ? Stage.Same : Stage.Newer;

    /// <summary>Why this PC or this account cannot have the app, or null when it can.</summary>
    public static string[]? Blocked(int build, int minimumBuild, bool isX64, string account, string signedIn)
    {
        if (build < minimumBuild)
            return [$"Screenbox Enhanced needs Windows 10 build {minimumBuild} or newer, and this PC has build {build}. Nothing was changed.", "Windows Update may have a newer version for this PC."];
        if (!isX64)
            return ["Screenbox Enhanced is made for PCs with a 64-bit Intel or AMD processor, and this PC has another kind. Nothing was changed."];
        if (signedIn.Length > 0 && !signedIn.Equals(account, StringComparison.OrdinalIgnoreCase))
            return [$"Setup is running as {account}, but {signedIn} is signed in. The app would go to the wrong account, so nothing was changed.", "Close Setup and open it again without Run as administrator."];
        return null;
    }

    public static Page For(Stage stage, Version package, Version? installed, bool isTrusted, string publisher, string[] problem)
    {
        const string App = "Screenbox Enhanced";
        (Command, string) close = (Command.Close, "Close"), open = (Command.Open, "Open Screenbox"), again = (Command.Install, "Try again");
        (Command, string) certificate = (Command.Certificate, "About the certificate");
        switch (stage)
        {
            case Stage.Start:
                var text = new List<string>();
                if (installed is null)
                {
                    text.Add("Watch and organise your own videos and music.");
                    text.Add("Installs for your Windows account and needs 200 MB of free space.");
                }
                else
                {
                    text.Add($"This updates version {Short(installed)}. Screenbox closes while it installs, and {Kept}.");
                }

                if (!isTrusted) text.Add("Windows will ask for permission once, to trust the certificate this app is signed with.");
                return new Page { Text = text.ToArray(), Buttons = [certificate, (Command.Install, installed is null ? "Install" : "Update")] };
            case Stage.Same:
                return new Page
                {
                    Text = [$"Version {Short(package)} is already installed.", $"If you install it again, Screenbox closes meanwhile, and {Kept}."],
                    Buttons = [(Command.Install, "Install again"), open],
                };
            case Stage.Ask:
                return new Page
                {
                    Steps = [(StepState.Now, "Waiting for you to answer Windows"), (StepState.Waiting, $"Install {App}")],
                    Text = [$"Windows is asking to run its own certificate tool, certutil, which adds {publisher} to the publishers this PC trusts for apps. Choose Yes to carry on."],
                    Buttons = [(Command.Cancel, "Cancel")],
                    HasMain = false,
                };
            case Stage.Run:
                return new Page { Steps = [(StepState.Done, "Certificate trusted"), (StepState.Now, $"Installing {App}")], HasProgress = true };
            case Stage.Done:
                return new Page
                {
                    Steps = [(StepState.Done, "Certificate trusted"), (StepState.Done, $"{App} installed")],
                    Text = ["You will find it in Start. From now on it can update itself in Settings, under Updates."],
                    Buttons = [close, open],
                };
            case Stage.Refused:
                return new Page
                {
                    Text = ["Nothing was installed, because Windows was not given permission to trust the certificate.", "Without it, Windows refuses apps from outside the Store."],
                    Buttons = [close, again],
                };
            case Stage.Newer:
                return new Page
                {
                    Text = [$"This PC already has version {Short(installed!)}, which is newer than this installer. Nothing was changed."],
                    Buttons = [close, open],
                };
            case Stage.Failed:
                return new Page { Text = problem, Buttons = [close, again] };
            default:
                return new Page { Text = problem, Buttons = [close] };
        }
    }

    /// <param name="isUntrusted">The certificate is still not trusted, whatever the code says.</param>
    public static string[] Explain(int code, Version? installed, bool isUntrusted = false) =>
    [
        (isUntrusted ? 0x800B0109 : unchecked((uint)code)) switch
        {
            0x80070070 or 0x80073CF4 => "There is not enough free space. Free 200 MB on the drive Windows is on, then try again.",
            0x80073CFF => "This PC is set to refuse apps from outside the Store. If a workplace or school manages it, ask them. Otherwise look for the developer settings in Windows Settings.",
            0x800B0109 => "Windows does not trust the certificate this app is signed with, so the app cannot be installed.",
            0x80073D02 => "Another open app is using a part that Screenbox needs. Close your other apps, then try again.",
            0x80073CF3 => "Windows could not add a part that the app needs, or another version of that part is in the way.",
            0x80073D06 => "A newer version is already on this PC, perhaps in another account.",
            0x80073CFB => "This PC has a different copy with the same version number. Remove that one in Windows Settings first. Its library goes with it.",
            _ => "Windows could not install the app.",
        },
        installed is null ? "Screenbox Enhanced was not installed." : $"You still have version {Short(installed)}, and {Kept}.",
        .. code == 0 ? Array.Empty<string>() : [$"Windows gave the code 0x{code:X8}."],
    ];

    public static string Short(Version version) => version.ToString(version.Revision > 0 ? 4 : 3);
}
