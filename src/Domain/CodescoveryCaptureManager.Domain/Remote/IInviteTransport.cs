using System;
using System.Threading;
using System.Threading.Tasks;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>Hand-shake service transport: <c>POST /api/shares</c> and the presenter WebSocket. Seam for tests.</summary>
    internal interface IInviteTransport
    {
        /// <exception cref="InviteServiceException">Unreachable or refused.</exception>
        Task<CreateShareResponse> CreateShareAsync(Uri serviceUrl, CreateShareRequest request, CancellationToken cancellationToken);

        /// <exception cref="InviteServiceException">Unreachable or refused.</exception>
        Task<IPresenterSocket> ConnectPresenterAsync(Uri serviceUrl, string code, string presenterToken, CancellationToken cancellationToken);
    }

    /// <summary>One presenter WebSocket. One reader and any number of senders (sends are serialized by the implementation).</summary>
    internal interface IPresenterSocket : IDisposable
    {
        Task SendAsync(string json, CancellationToken cancellationToken);

        /// <returns>The next text frame, or null when the socket closed.</returns>
        Task<string> ReceiveAsync(CancellationToken cancellationToken);

        Task CloseAsync(CancellationToken cancellationToken);
    }

    internal sealed class InviteServiceException : Exception
    {
        public InviteServiceException(bool refused, string message, Exception inner = null, bool gone = false) : base(message, inner)
        {
            Refused = refused;
            Gone = gone;
        }

        /// <summary>The service does not know the share (404 / not-found, or the token no longer matches): retrying cannot help.</summary>
        public bool Gone { get; }

        /// <summary>The service answered and said no; false = could not reach it.</summary>
        public bool Refused { get; }
    }

    /// <summary>Checks and builds the addresses of the hand-shake service.</summary>
    internal static class InviteServiceAddress
    {
        /// <summary>https anywhere, http only on loopback; never the placeholder; no query or fragment.</summary>
        public static bool IsUsable(Uri serviceUrl)
        {
            if (serviceUrl == null || !serviceUrl.IsAbsoluteUri) return false;
            if (Uri.Compare(serviceUrl, new Uri(RemoteShareOptions.PlaceholderServiceUrl), UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0) return false;
            if (serviceUrl.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(serviceUrl.Query) || !string.IsNullOrEmpty(serviceUrl.Fragment)) return false;
            if (!string.IsNullOrEmpty(serviceUrl.UserInfo)) return false;
            if (serviceUrl.Scheme == Uri.UriSchemeHttps) return true;
            return serviceUrl.Scheme == Uri.UriSchemeHttp && serviceUrl.IsLoopback;
        }

        public static Uri Base(Uri serviceUrl)
        {
            var text = serviceUrl.GetLeftPart(UriPartial.Path);
            return new Uri(text.EndsWith('/') ? text : text + "/");
        }

        public static Uri CreateShare(Uri serviceUrl) => new Uri(Base(serviceUrl), "api/shares");

        public static Uri PresenterSocket(Uri serviceUrl, string code)
        {
            var http = new Uri(Base(serviceUrl), $"api/shares/{code}/presenter");
            var builder = new UriBuilder(http) { Scheme = http.Scheme == Uri.UriSchemeHttps ? "wss" : "ws" };
            return builder.Uri;
        }

        /// <summary><c>{service}/s/{code}#k={secret}</c>. Contains the secret: never log it.</summary>
        public static Uri Link(Uri serviceUrl, string code, string secret)
            => new Uri(Base(serviceUrl), $"s/{code}#{InviteProtocol.LinkFragmentKey}={secret}");
    }
}
