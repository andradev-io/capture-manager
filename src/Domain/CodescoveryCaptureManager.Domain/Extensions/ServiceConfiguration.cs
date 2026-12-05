using System;
using System.Collections.Generic;
using CodescoveryCaptureManager.Domain.Interfaces;
using CodescoveryCaptureManager.Domain.Remote;
using CodescoveryCaptureManager.Domain.Services;
using CodescoveryCaptureManager.Domain.Streaming;
using CodescoveryCaptureManager.Domain.Structs;
using Microsoft.Extensions.DependencyInjection;

namespace CodescoveryCaptureManager.Domain.Extensions
{
    public static class ServiceConfiguration
    {

        public static IServiceCollection AddWindowsProcessServices(this IServiceCollection services, ServiceLifetime serviceLifetime = ServiceLifetime.Scoped)
        => services.InjectService<IWindowsProcessServices, WindowsProcessServices>(serviceLifetime);

        public static IServiceCollection AddFocusBridge(this IServiceCollection services)
        {
            services.AddSingleton(_ => FocusBridgeOptions.FromEnvironment());
            services.AddSingleton<IVideoStream, VideoStreamService>();
            return services.InjectService<IFocusBridge, FocusBridgeService>(ServiceLifetime.Singleton);
        }

        /// <summary>
        /// "Invite" (share by link, peer to peer). Needs <see cref="AddFocusBridge"/> and <see cref="AddProfiles"/>.
        /// Resolving the service opens nothing: the first network call happens in <see cref="IRemoteShareService.StartAsync"/>.
        /// </summary>
        public static IServiceCollection AddRemoteShare(this IServiceCollection services)
        {
            services.AddSingleton(_ => RemoteShareOptions.FromEnvironment());
            services.AddSingleton<IRemoteSharePolicy, RegistryRemoteSharePolicy>();
            services.AddSingleton<IRemoteShareService>(provider => new RemoteShareService(
                provider.GetRequiredService<IRemoteSharePolicy>(),
                provider.GetRequiredService<IProfileService>(),
                provider.GetRequiredService<IVideoStream>(),
                provider.GetRequiredService<IFocusBridge>(),
                provider.GetRequiredService<RemoteShareOptions>()));
            return services;
        }

        public static IServiceCollection AddProfiles(this IServiceCollection services)
        {
            services.AddSingleton<IProfileStore>(_ => new JsonProfileStore(JsonProfileStore.DefaultDirectory));
            return services.InjectService<IProfileService, ProfileService>(ServiceLifetime.Singleton);
        }

        public static IServiceCollection AddCapturableWindowsMonitoringService(this IServiceCollection services,
            ServiceLifetime serviceLifetime = ServiceLifetime.Scoped)
        {
            services.AddSingleton<IDictionary<IntPtr, CapturableWindow>>(c => new Dictionary<IntPtr, CapturableWindow>());
            services.InjectService<ICapturableWindowsMonitoringService, CapturableWindowsMonitoringService>(
                serviceLifetime);
            return services;
        }

        public static IServiceCollection InjectService<TService>(this IServiceCollection services,
            ServiceLifetime serviceLifetime = ServiceLifetime.Scoped) where TService : class
        => serviceLifetime switch
        {
            ServiceLifetime.Singleton => services.AddSingleton<TService>(),
            ServiceLifetime.Scoped => services.AddScoped<TService>(),
            ServiceLifetime.Transient => services.AddTransient<TService>(),
            _ => services
        };

        public static IServiceCollection InjectService<TService, TImplementation>(this IServiceCollection services,
            ServiceLifetime serviceLifetime = ServiceLifetime.Scoped)
            where TService : class
            where TImplementation : class, TService

       => serviceLifetime switch
       {
           ServiceLifetime.Singleton => services.AddSingleton<TService, TImplementation>(),
           ServiceLifetime.Scoped => services.AddScoped<TService, TImplementation>(),
           ServiceLifetime.Transient => services.AddTransient<TService, TImplementation>(),
           _ => services
       };

        public static IServiceCollection InjectService<TService>(this IServiceCollection services, TService service,
            ServiceLifetime serviceLifetime = ServiceLifetime.Scoped)
            where TService : class
       => serviceLifetime switch
       {
           ServiceLifetime.Singleton => services.AddSingleton<TService>(s => service),
           ServiceLifetime.Scoped => services.AddScoped<TService>(s => service),
           ServiceLifetime.Transient => services.AddTransient<TService>(s => service),
           _ => services
       };

    }
}
