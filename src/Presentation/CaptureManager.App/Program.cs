using System;
using CaptureManager.App.Helpers;
using CaptureManager.App.Tray;
using CaptureManager.Domain.Diagnostics;
using Velopack;

namespace CaptureManager.App
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            // Uninstall removes the app folder but not our "Start with Windows" entry: drop it here.
            VelopackApp.Build()
                .OnBeforeUninstallFastCallback(_ => StartupRegistration.SetEnabled(false))
                .Run();

            using var instance = SingleInstance.TryAcquire();
            if (instance == null) return;

            AppLog.Start();
            CrashReporter.Register();
            AppLog.Info($"Started. {AppInfo.DiagnosticInfo().ReplaceLineEndings("; ")}");
            try
            {
                var app = new App(instance);
                app.InitializeComponent();
                var exitCode = app.Run();
                AppLog.Info($"Exited with code {exitCode}.");
            }
            finally
            {
                AppLog.Stop();
            }
        }
    }
}
