using System;
using System.Linq;
using System.Threading;
using System.Windows;

namespace GotifyClient
{
    public partial class App : Application
    {
        private EventWaitHandle showRequest;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            bool minimized = e.Args.Contains(Autostart.MinimizedArgument, StringComparer.OrdinalIgnoreCase);

            // Exists as long as the first instance runs, a second one uses it to bring up that window
            showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GotifyClient.ShowWindow", out bool isFirstInstance);
            if (!isFirstInstance)
            {
                if (!minimized)
                {
                    showRequest.Set();
                }
                Shutdown();
                return;
            }

            var window = new MainWindow();
            ThreadPool.RegisterWaitForSingleObject(
                showRequest, (_, _) => Dispatcher.BeginInvoke(window.ShowWindow), null, Timeout.Infinite, executeOnlyOnce: false);
            window.Start(minimized);
        }
    }
}
