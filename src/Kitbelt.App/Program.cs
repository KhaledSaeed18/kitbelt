using Kitbelt.Core;
using Kitbelt.Native;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Kitbelt;

public static class Program
{
    [STAThread]
    private static void Main(string[] arguments)
    {
        var options = StartOptions.From(arguments);
        SettingsFolder.Current = options.SettingsFolder;

        // Kitbelt runs once for each settings folder. Starting it again shows the one that runs.
        using var running = new RunningKitbelt(options.SettingsFolder);
        if (!running.IsFirst)
        {
            if (!options.IsHidden)
            {
                running.ShowFirst();
            }

            return;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(start =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App(options, running.Name);
        });
    }
}
