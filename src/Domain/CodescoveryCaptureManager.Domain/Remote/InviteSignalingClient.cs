using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// Real transport to the hand-shake service: HttpClient for <c>POST /api/shares</c>, ClientWebSocket for the
    /// presenter socket (Bearer token, no Origin header). Nothing is created on the network until a method is called.
    /// </summary>
    internal sealed class InviteSignalingClient : IInviteTransport, IDisposable
    {
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
        private readonly Lazy<HttpClient> _http = new Lazy<HttpClient>(CreateHttpClient, LazyThreadSafetyMode.ExecutionAndPublication);

        private static HttpClient CreateHttpClient()
        {
            var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = true };
            return new HttpClient(handler) { Timeout = RequestTimeout };
        }

        public async Task<CreateShareResponse> CreateShareAsync(Uri serviceUrl, CreateShareRequest request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response;
            try
            {
                response = await _http.Value.PostAsJsonAsync(InviteServiceAddress.CreateShare(serviceUrl), request, InviteProtocol.Json, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
            {
                throw new InviteServiceException(false, "Invite service unreachable.", ex);
            }

            using (response)
            {
                if (response.StatusCode != HttpStatusCode.Created && response.StatusCode != HttpStatusCode.OK)
                    throw new InviteServiceException(true, $"Invite service refused the share (HTTP {(int)response.StatusCode}).");

                CreateShareResponse body;
                try
                {
                    body = await response.Content.ReadFromJsonAsync<CreateShareResponse>(InviteProtocol.Json, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is System.Text.Json.JsonException || ex is NotSupportedException)
                {
                    throw new InviteServiceException(true, "Invite service answered something unexpected.", ex);
                }

                if (body == null || !InviteProtocol.IsId(body.Code) || !InviteProtocol.IsSecret(body.PresenterToken) || body.MaxViewers < 1)
                    throw new InviteServiceException(true, "Invite service answered something unexpected.");
                return body;
            }
        }

        public async Task<IPresenterSocket> ConnectPresenterAsync(Uri serviceUrl, string code, string presenterToken, CancellationToken cancellationToken)
        {
            var socket = new ClientWebSocket();
            socket.Options.SetRequestHeader("Authorization", "Bearer " + presenterToken);
            socket.Options.KeepAliveInterval = TimeSpan.Zero; // the protocol pings itself
            socket.Options.CollectHttpResponseDetails = true;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(RequestTimeout);
                await socket.ConnectAsync(InviteServiceAddress.PresenterSocket(serviceUrl, code), timeout.Token).ConfigureAwait(false);
                return new PresenterWebSocket(socket);
            }
            catch (Exception ex) when (ex is WebSocketException || ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                var status = socket.HttpStatusCode;
                var refused = status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound;
                var gone = status is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized;
                socket.Dispose();
                throw new InviteServiceException(refused, refused ? "Invite service refused the connection." : "Invite service unreachable.", ex, gone);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (_http.IsValueCreated) _http.Value.Dispose();
        }

        private sealed class PresenterWebSocket : IPresenterSocket
        {
            private readonly ClientWebSocket _socket;
            private readonly SemaphoreSlim _sendGate = new SemaphoreSlim(1, 1);
            private readonly byte[] _buffer = new byte[InviteProtocol.MaxWsMessageBytes];

            public PresenterWebSocket(ClientWebSocket socket)
            {
                _socket = socket;
            }

            public async Task SendAsync(string json, CancellationToken cancellationToken)
            {
                var payload = Encoding.UTF8.GetBytes(json);
                try
                {
                    await _sendGate.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                try
                {
                    if (_socket.State != WebSocketState.Open) return;
                    await _socket.SendAsync(payload, WebSocketMessageType.Text, true, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is WebSocketException || ex is ObjectDisposedException)
                {
                    // The receive loop notices the closed socket and reconnects.
                }
                finally
                {
                    _sendGate.Release();
                }
            }

            public async Task<string> ReceiveAsync(CancellationToken cancellationToken)
            {
                try
                {
                    while (_socket.State == WebSocketState.Open)
                    {
                        var count = 0;
                        ValueWebSocketReceiveResult part;
                        do
                        {
                            if (count == _buffer.Length) return null; // larger than the protocol allows: treat as broken
                            part = await _socket.ReceiveAsync(_buffer.AsMemory(count), cancellationToken).ConfigureAwait(false);
                            count += part.Count;
                        } while (!part.EndOfMessage);

                        if (part.MessageType == WebSocketMessageType.Close)
                        {
                            // Complete the closing handshake so the service is not left waiting.
                            await CloseAsync(cancellationToken).ConfigureAwait(false);
                            return null;
                        }
                        if (part.MessageType == WebSocketMessageType.Text) return Encoding.UTF8.GetString(_buffer, 0, count);
                    }
                }
                catch (Exception ex) when (ex is WebSocketException || ex is ObjectDisposedException)
                {
                }
                return null;
            }

            public async Task CloseAsync(CancellationToken cancellationToken)
            {
                try
                {
                    if (_socket.State == WebSocketState.Open || _socket.State == WebSocketState.CloseReceived)
                        await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is WebSocketException || ex is ObjectDisposedException || ex is OperationCanceledException)
                {
                }
            }

            public void Dispose()
            {
                // The send gate is not disposed: a send racing with Dispose must not throw on Release.
                _socket.Dispose();
            }
        }
    }
}
