using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Remote;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    /// <summary>The real HTTP / WebSocket transport against a loopback stand-in for the Worker (no internet).</summary>
    public sealed class InviteSignalingClientTests
    {
        private const string Code = "oKGio6SlpqeoqaqrrK2urw";
        private const string Token = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";

        [Fact]
        public async Task CreateShare_PostsJsonWithoutOriginAndParsesTheAnswer()
        {
            using var server = new LoopbackServer();
            string body = null, origin = "unset", contentType = null, path = null;
            var serving = server.ServeOnceAsync(async context =>
            {
                path = context.Request.Url.AbsolutePath;
                origin = context.Request.Headers["Origin"];
                contentType = context.Request.ContentType;
                using (var reader = new StreamReader(context.Request.InputStream)) body = await reader.ReadToEndAsync();
                await WriteJsonAsync(context.Response, 201, $"{{\"code\":\"{Code}\",\"presenterToken\":\"{Token}\",\"expiresAt\":1700000000000,\"maxViewers\":4}}");
            });
            using var client = new InviteSignalingClient();

            var response = await client.CreateShareAsync(server.BaseUrl, new CreateShareRequest(1, 4, 600), CancellationToken.None);
            await serving;

            Assert.Equal("/api/shares", path);
            Assert.Null(origin);
            Assert.StartsWith("application/json", contentType);
            Assert.Equal("{\"v\":1,\"maxViewers\":4,\"lifetimeSeconds\":600}", body);
            Assert.Equal(new CreateShareResponse(Code, Token, 1700000000000, 4), response);
        }

        [Theory]
        [InlineData(429)]
        [InlineData(403)]
        public async Task CreateShare_ErrorStatus_IsRefused(int status)
        {
            using var server = new LoopbackServer();
            var serving = server.ServeOnceAsync(context => WriteJsonAsync(context.Response, status, "{\"error\":\"rate-limited\"}"));
            using var client = new InviteSignalingClient();

            var error = await Assert.ThrowsAsync<InviteServiceException>(() => client.CreateShareAsync(server.BaseUrl, new CreateShareRequest(1, 4, 600), CancellationToken.None));
            await serving;

            Assert.True(error.Refused);
        }

        [Fact]
        public async Task CreateShare_NobodyListening_IsUnreachable()
        {
            using var client = new InviteSignalingClient();
            var port = LoopbackServer.FreePort();

            var error = await Assert.ThrowsAsync<InviteServiceException>(() => client.CreateShareAsync(new Uri($"http://127.0.0.1:{port}/"), new CreateShareRequest(1, 4, 600), CancellationToken.None));

            Assert.False(error.Refused);
        }

        [Fact]
        public async Task PresenterSocket_SendsBearerTokenNoOriginAndExchangesFrames()
        {
            using var server = new LoopbackServer();
            string authorization = null, origin = "unset", path = null, received = null;
            var serving = server.ServeOnceAsync(async context =>
            {
                path = context.Request.Url.AbsolutePath;
                authorization = context.Request.Headers["Authorization"];
                origin = context.Request.Headers["Origin"];
                var socket = (await context.AcceptWebSocketAsync(null)).WebSocket;
                await socket.SendAsync(Encoding.UTF8.GetBytes("{\"t\":\"ready\"}"), WebSocketMessageType.Text, true, CancellationToken.None);
                var buffer = new byte[1024];
                var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
                received = Encoding.UTF8.GetString(buffer, 0, result.Count);
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            });
            using var client = new InviteSignalingClient();

            using var presenter = await client.ConnectPresenterAsync(server.BaseUrl, Code, Token, CancellationToken.None);
            var first = await presenter.ReceiveAsync(CancellationToken.None);
            await presenter.SendAsync("{\"t\":\"ping\"}", CancellationToken.None);
            var afterClose = await presenter.ReceiveAsync(CancellationToken.None);
            await serving;

            Assert.Equal($"/api/shares/{Code}/presenter", path);
            Assert.Equal("Bearer " + Token, authorization);
            Assert.Null(origin);
            Assert.Equal("{\"t\":\"ready\"}", first);
            Assert.Equal("{\"t\":\"ping\"}", received);
            Assert.Null(afterClose);
        }

        [Fact]
        public async Task PresenterSocket_Unauthorized_IsRefused()
        {
            using var server = new LoopbackServer();
            var serving = server.ServeOnceAsync(context => WriteJsonAsync(context.Response, 401, "{\"error\":\"unauthorized\"}"));
            using var client = new InviteSignalingClient();

            var error = await Assert.ThrowsAsync<InviteServiceException>(() => client.ConnectPresenterAsync(server.BaseUrl, Code, Token, CancellationToken.None));
            await serving;

            Assert.True(error.Refused);
        }

        private static async Task WriteJsonAsync(HttpListenerResponse response, int status, string json)
        {
            var payload = Encoding.UTF8.GetBytes(json);
            response.StatusCode = status;
            response.ContentType = "application/json";
            response.ContentLength64 = payload.Length;
            await response.OutputStream.WriteAsync(payload);
            response.Close();
        }

        private sealed class LoopbackServer : IDisposable
        {
            private readonly HttpListener _listener = new HttpListener();

            public LoopbackServer()
            {
                var port = FreePort();
                BaseUrl = new Uri($"http://127.0.0.1:{port}/");
                _listener.Prefixes.Add(BaseUrl.ToString());
                _listener.Start();
            }

            public Uri BaseUrl { get; }

            public static int FreePort()
            {
                var probe = new TcpListener(IPAddress.Loopback, 0);
                probe.Start();
                var port = ((IPEndPoint)probe.LocalEndpoint).Port;
                probe.Stop();
                return port;
            }

            public async Task ServeOnceAsync(Func<HttpListenerContext, Task> handler)
            {
                var context = await _listener.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
                await handler(context).WaitAsync(TimeSpan.FromSeconds(10));
            }

            public void Dispose() => _listener.Close();
        }
    }
}
