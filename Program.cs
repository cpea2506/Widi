using System.Runtime.InteropServices;

using Microsoft.UI.Dispatching;
using Microsoft.Windows.AppLifecycle;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Widi;

/// <summary>
/// Custom entry point so that only one instance runs. That instance owns the tray icon and the hotkeys,
/// and later launches are redirected to it.
/// </summary>
public static class Program
{
    [STAThread]
    private static int Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        var mainInstance = AppInstance.FindOrRegisterForKey("Widi.Main");

        if (!mainInstance.IsCurrent)
        {
            var arguments = AppInstance.GetCurrent().GetActivatedEventArgs();
            using var done = new ManualResetEventSlim();

            Task.Run(async () =>
            {
                await mainInstance.RedirectActivationToAsync(arguments);
                done.Set();
            });
            done.Wait();

            return 0;
        }

        Microsoft.UI.Xaml.Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });

        return 0;
    }
}
