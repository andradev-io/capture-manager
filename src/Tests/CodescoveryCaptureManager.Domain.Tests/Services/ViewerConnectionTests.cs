using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Services;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Services
{
    public sealed class ViewerConnectionTests
    {
        private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(150);
        private static readonly TimeSpan LongTimeout = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan TestLimit = TimeSpan.FromSeconds(10);
        private static readonly byte[] Frame = { 1, 1, 0 };

        [Fact]
        public async Task BroadcastTextAsync_OneViewerStuckOnVideo_OthersGetTheTextAtOnce()
        {
            var stuckSocket = new FakeWebSocket { NeverCompletes = true };
            var healthySocket = new FakeWebSocket();
            var stuck = new ViewerConnection(stuckSocket, LongTimeout);
            var healthy = new ViewerConnection(healthySocket, LongTimeout);
            Assert.True(stuck.TrySendVideo(Frame, true, CancellationToken.None));

            var broadcast = ViewerConnection.BroadcastTextAsync(new[] { stuck, healthy }, "paused", CancellationToken.None);

            await healthySocket.TextSent.Task.WaitAsync(TestLimit);
            Assert.False(broadcast.IsCompleted);
            Assert.Empty(stuckSocket.Texts);
        }

        [Fact]
        public async Task TrySendVideo_ViewerNeverTakesTheFrame_IsDisconnectedAfterTheTimeout()
        {
            var socket = new FakeWebSocket { NeverCompletes = true };
            var viewer = new ViewerConnection(socket, ShortTimeout);

            Assert.True(viewer.TrySendVideo(Frame, true, CancellationToken.None));

            await socket.Aborted.Task.WaitAsync(TestLimit);
            Assert.False(viewer.IsOpen);
        }

        [Fact]
        public async Task SendTextAsync_ViewerStuckOnVideo_ReturnsOnceTheViewerIsDisconnected()
        {
            var socket = new FakeWebSocket { NeverCompletes = true };
            var viewer = new ViewerConnection(socket, ShortTimeout);
            Assert.True(viewer.TrySendVideo(Frame, true, CancellationToken.None));

            await viewer.SendTextAsync("paused", CancellationToken.None).WaitAsync(TestLimit);

            Assert.False(viewer.IsOpen);
        }

        [Fact]
        public void TrySendVideo_PreviousFrameStillBeingSent_DropsTheFrameAndThenWaitsForAKeyFrame()
        {
            var socket = new FakeWebSocket { NeverCompletes = true };
            var viewer = new ViewerConnection(socket, LongTimeout);
            Assert.True(viewer.TrySendVideo(Frame, true, CancellationToken.None));

            Assert.False(viewer.TrySendVideo(Frame, false, CancellationToken.None));

            socket.NeverCompletes = false;
            socket.CompletePending();
            Assert.False(viewer.TrySendVideo(Frame, false, CancellationToken.None));
            Assert.True(viewer.TrySendVideo(Frame, true, CancellationToken.None));
        }

        [Fact]
        public async Task SendTextAsync_SeveralMessages_ArriveInTheOrderSent()
        {
            var socket = new FakeWebSocket();
            var viewer = new ViewerConnection(socket, LongTimeout);

            await Task.WhenAll(viewer.SendTextAsync("first", CancellationToken.None), viewer.SendTextAsync("second", CancellationToken.None)).WaitAsync(TestLimit);

            Assert.Equal(new[] { "first", "second" }, socket.Texts);
        }

        /// <summary>A socket whose sends complete at once, or never (a viewer that stopped reading) until aborted or cancelled.</summary>
        private sealed class FakeWebSocket : WebSocket
        {
            private readonly object _sync = new object();
            private readonly List<TaskCompletionSource<bool>> _pending = new List<TaskCompletionSource<bool>>();
            private WebSocketState _state = WebSocketState.Open;

            public volatile bool NeverCompletes;
            public List<string> Texts { get; } = new List<string>();
            public TaskCompletionSource<bool> TextSent { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> Aborted { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public override WebSocketCloseStatus? CloseStatus => null;
            public override string CloseStatusDescription => null;
            public override WebSocketState State => _state;
            public override string SubProtocol => null;

            public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
            {
                if (NeverCompletes)
                {
                    var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    lock (_sync) _pending.Add(pending);
                    cancellationToken.Register(() => pending.TrySetCanceled(cancellationToken));
                    return pending.Task;
                }

                if (messageType == WebSocketMessageType.Text)
                {
                    lock (_sync) Texts.Add(System.Text.Encoding.UTF8.GetString(buffer.Array, buffer.Offset, buffer.Count));
                    TextSent.TrySetResult(true);
                }
                return Task.CompletedTask;
            }

            public void CompletePending()
            {
                List<TaskCompletionSource<bool>> pending;
                lock (_sync)
                {
                    pending = new List<TaskCompletionSource<bool>>(_pending);
                    _pending.Clear();
                }
                foreach (var send in pending) send.TrySetResult(true);
                // The connection releases its send lock in a continuation: let it run before the caller goes on.
                Thread.Sleep(100);
            }

            public override void Abort()
            {
                _state = WebSocketState.Aborted;
                Aborted.TrySetResult(true);
            }

            public override Task CloseAsync(WebSocketCloseStatus closeStatus, string statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
            public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
            public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken) => new TaskCompletionSource<WebSocketReceiveResult>().Task;
            public override void Dispose() { }
        }
    }
}
