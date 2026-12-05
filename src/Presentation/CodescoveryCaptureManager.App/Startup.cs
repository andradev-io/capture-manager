using System;
using CodescoveryCaptureManager.App.Windows;
using CodescoveryCaptureManager.Domain.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace CodescoveryCaptureManager.App
{
    internal class Startup
    {
        private readonly IDisposable _parent;
        private readonly IServiceCollection _services;
        private IServiceProvider _serviceProvider;
        public IServiceProvider ServiceProvider => _serviceProvider ??= _services?.BuildServiceProvider();

        public Startup(IDisposable parent=null)
        {
            _parent = parent;
            _services = ConfigureServices(new ServiceCollection());
        }
        private IServiceCollection ConfigureServices(IServiceCollection services)
        {
            if(_parent!=null)
                services.AddScoped(p => _parent);

            services.AddCapturableWindowsMonitoringService();
            services.AddWindowsProcessServices();
            services.AddFocusBridge();
            services.AddProfiles();
#if DEBUG
            // Invite UI without the real service: only with CAPTURE_MANAGER_FAKE_INVITE=1. Integration replaces this
            // with services.AddRemoteShare(); with neither registered, the Invite UI is invisible.
            if (Environment.GetEnvironmentVariable("CAPTURE_MANAGER_FAKE_INVITE") == "1")
                services.AddSingleton<CodescoveryCaptureManager.Domain.Interfaces.IRemoteShareService, Remote.FakeRemoteShareService>();
#endif
            services.AddTransient<CapturedWindows>();
            return services;
        }
    }
}
