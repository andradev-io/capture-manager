using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Windows.System;
using CodescoveryCaptureManager.App.Helpers;
using CodescoveryCaptureManager.App.Tray;
using CodescoveryCaptureManager.App.Updates;
using CodescoveryCaptureManager.App.Windows;
using CodescoveryCaptureManager.Domain.Helpers;
using CodescoveryCaptureManager.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace CodescoveryCaptureManager.App
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application, IDisposable
    {
        private DispatcherQueueController _controller;
        private readonly Startup _startup;
        private readonly SingleInstance _singleInstance;
        private TrayIconController _tray;

        /// <summary>Set when the user (tray menu) or Windows asks to quit: closing the window then really exits.</summary>
        public bool ExitRequested { get; private set; }

        public App(SingleInstance singleInstance)
        {
            _singleInstance = singleInstance;
            _startup = new Startup(this);
            _controller = CoreMessagingHelper.CreateDispatcherQueueControllerForCurrentThread();
            SessionEnding += (_, _) => ExitRequested = true;
            DispatcherUnhandledException += OnDispatcherUnhandledException;
        }

        // A failure on the UI thread leaves the capture window in an unknown state: record it, tell the user, quit.
        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            if (!CrashReporter.ReportFatal(e.Exception)) return;

            ExitRequested = true;
            Shutdown(CrashReporter.CrashExitCode);
        }

        private void App_OnStartup(object sender, StartupEventArgs e)
        {
            var provider = _startup.ServiceProvider;
            var mainWindow = provider.GetRequiredService<CapturedWindows>();
            var profileService = provider.GetRequiredService<IProfileService>();
            _tray = new TrayIconController(mainWindow, profileService, provider.GetRequiredService<IFocusBridge>(), Exit);
            _singleInstance.ListenForShowRequests(() => Dispatcher.Invoke(mainWindow.ShowFromTray));

            if (e.Args.Contains(StartupRegistration.TrayArgument)) mainWindow.StartHidden();
            else mainWindow.Show();

            _ = new UpdateService().StageUpdateAsync(profileService.Settings);
        }

        private void Exit()
        {
            ExitRequested = true;
            MainWindow?.Close();
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Normally already stopped when the window closed; the controller makes the second call a no-op.
            (MainWindow as CapturedWindows)?.Invite?.StopForExit();
            _tray?.Dispose();
            base.OnExit(e);
        }

        public void Dispose()
        {
            MainWindow?.Close();
        }
    }
}
