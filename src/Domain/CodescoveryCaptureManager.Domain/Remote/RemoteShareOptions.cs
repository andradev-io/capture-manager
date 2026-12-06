using System;
using System.Collections.Generic;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// Fixed settings of "Invite". Viewer limit and link lifetime come from <see cref="Profiles.AppSettings"/>
    /// (user settings) and are clamped to the ranges below; the rest from environment variables (WP-B adds FromEnvironment).
    /// </summary>
    public sealed class RemoteShareOptions
    {
        /// <summary>The owner's hand-shake service (src/Remote/invite-worker, deployed by the "deploy invite worker" workflow).</summary>
        public const string DefaultServiceUrl = "https://cm.wk.andradev.io/";

        /// <summary>
        /// Stands for "no service": used when <see cref="ServiceUrlVariable"/> is set to something that is not a URL.
        /// The .invalid TLD never resolves, so nothing is called by accident; StartAsync reports ServiceNotConfigured.
        /// </summary>
        public const string PlaceholderServiceUrl = "https://invite.capture-manager.invalid/";

        /// <summary>Hand-shake service base URL, e.g. http://127.0.0.1:8787 for <c>wrangler dev</c>. Must be https unless loopback.</summary>
        public const string ServiceUrlVariable = "CAPTURE_MANAGER_INVITE_URL";

        /// <summary>Comma-separated STUN URLs, e.g. <c>stun:stun.cloudflare.com:3478</c>. Only <c>stun:</c> URLs are accepted.</summary>
        public const string StunServersVariable = "CAPTURE_MANAGER_STUN";

        public const string DefaultStunServer = "stun:stun.cloudflare.com:3478";

        public const int DefaultViewerLimit = 5;
        public const int MinViewerLimit = 1;
        public const int MaxViewerLimit = 10;

        public const int DefaultLinkLifetimeMinutes = 120;
        public const int MinLinkLifetimeMinutes = 5;
        public const int MaxLinkLifetimeMinutes = 480;

        public Uri ServiceUrl { get; set; } = new Uri(DefaultServiceUrl);

        public IReadOnlyList<string> StunServers { get; set; } = new[] { DefaultStunServer };

        /// <summary>Allowed viewer that is not connected this long after its answer was applied: "could not connect".</summary>
        public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(10);

        /// <summary>Allowed viewer not connected this long after Allow (offer never answered): slot freed.</summary>
        public TimeSpan HandshakeTimeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>Longest wait for ICE gathering before the offer is sent (non-trickle).</summary>
        public TimeSpan IceGatheringTimeout { get; set; } = TimeSpan.FromMilliseconds(2500);

        /// <summary>Connection to the hand-shake service lost this long: the share ends (ServiceLost).</summary>
        public TimeSpan ReconnectGrace { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>Browser key-frame requests (PLI / FIR) let through at most once per this interval (RequestLimiter).</summary>
        public TimeSpan KeyFrameRequestInterval { get; set; } = TimeSpan.FromSeconds(1);

        /// <summary>Keep-alive ping on the presenter WebSocket.</summary>
        public TimeSpan PingInterval { get; set; } = TimeSpan.FromSeconds(25);

        /// <summary>
        /// Service URL from <see cref="ServiceUrlVariable"/> (<see cref="DefaultServiceUrl"/> when unset or blank, the
        /// placeholder when set but not an absolute URL, so a mistyped value never falls back to the public service; https is
        /// checked at StartAsync) and STUN servers from <see cref="StunServersVariable"/> (only <c>stun:</c> URLs; default Cloudflare).
        /// </summary>
        public static RemoteShareOptions FromEnvironment() => FromEnvironment(Environment.GetEnvironmentVariable);

        internal static RemoteShareOptions FromEnvironment(Func<string, string> variable)
        {
            var options = new RemoteShareOptions();

            var url = variable(ServiceUrlVariable)?.Trim();
            if (!string.IsNullOrEmpty(url))
                options.ServiceUrl = Uri.TryCreate(url, UriKind.Absolute, out var serviceUrl) ? serviceUrl : new Uri(PlaceholderServiceUrl);

            var stun = new List<string>();
            foreach (var part in (variable(StunServersVariable) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (part.StartsWith("stun:", StringComparison.OrdinalIgnoreCase) && part.Length > 5 && !part.Contains(' ')) stun.Add(part);
            if (stun.Count > 0) options.StunServers = stun;

            return options;
        }
    }
}
