using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Windows.ApplicationModel.ExtendedExecution;

namespace Screenbox.Core.Helpers;

internal static class ExtendedExecution
{
    /// <summary>
    /// Asks Windows not to pause the app while it is minimised, which would break a download or stall a save. Lasts until the
    /// session is disposed. Null when Windows can't.
    /// </summary>
    public static async Task<ExtendedExecutionSession?> KeepRunningAsync()
    {
        try
        {
            var session = new ExtendedExecutionSession { Reason = ExtendedExecutionReason.Unspecified };
            session.Revoked += (_, _) => { };
            await session.RequestExtensionAsync();
            return session;
        }
        catch (Exception e)
        {
            DefaultLogging.CreateLogger(nameof(ExtendedExecution)).LogWarning("Windows may pause the app ({ExceptionType}).", e.GetType().Name);
            return null;
        }
    }
}
