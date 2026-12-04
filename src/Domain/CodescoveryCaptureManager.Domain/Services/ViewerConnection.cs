using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Diagnostics;

namespace CodescoveryCaptureManager.Domain.Services
{
    /// <summary>
    /// One browser connection. Text messages are queued in order; video drops frames instead of queueing.
    /// A viewer that does not take a message within the send timeout is disconnected: its page reconnects by itself,
    /// and a viewer that cannot be told "blurred" or "paused" must not keep the connection (and the last picture).
    /// </summary>
    internal sealed class ViewerConnection : IDisposable
    {
        public static readonly TimeSpan DefaultSendTimeout = TimeSpan.FromSeconds(3);

        private readonly WebSocket _socket;
        private readonly TimeSpan _sendTimeout;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private volatile bool _needsKeyFrame = true;
        private int _dropped;

        public ViewerConnection(WebSocket socket, TimeSpan sendTimeout)
        {
            _socket = socket ?? throw new ArgumentNullException(nameof(socket));
            _sendTimeout = sendTimeout;
        }

        public bool IsOpen => _socket.State == WebSocketState.Open;

        /// <summary>Sends to every open viewer at the same time, so one that is slow to take it delays nobody else.</summary>
        public static Task BroadcastTextAsync(IEnumerable<ViewerConnection> viewers, string message, CancellationToken cancellationToken)
            => Task.WhenAll(viewers.Where(viewer => viewer.IsOpen).Select(viewer => viewer.SendTextAsync(message, cancellationToken)).ToList());

        public async Task SendTextAsync(string message, CancellationToken cancellationToken)
        {
            if (message == null || !IsOpen) return;
            if (!await TryTakeSendLockAsync(cancellationToken)) return;

            try
            {
                await SendWithTimeoutAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, cancellationToken);
            }
            catch (Exception ex)
            {
                if (_dropped == 0) AppLog.Warning($"Focus bridge send failed. {ex.Message}");
            }
            finally
            {
                _sendLock.Release();
            }
        }

        /// <returns>False when this client lost frames and needs a new key frame.</returns>
        public bool TrySendVideo(byte[] payload, bool isKeyFrame, CancellationToken cancellationToken)
        {
            if (!IsOpen) return true;
            if (_needsKeyFrame && !isKeyFrame) return false;
            if (!_sendLock.Wait(0))
            {
                _needsKeyFrame = true;
                return false;
            }

            _needsKeyFrame = false;
            _ = SendVideoAsync(payload, cancellationToken);
            return true;
        }

        private async Task SendVideoAsync(byte[] payload, CancellationToken cancellationToken)
        {
            try
            {
                await SendWithTimeoutAsync(payload, WebSocketMessageType.Binary, cancellationToken);
            }
            catch (Exception)
            {
                _needsKeyFrame = true;
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private async Task<bool> TryTakeSendLockAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _sendLock.WaitAsync(cancellationToken);
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        private async Task SendWithTimeoutAsync(byte[] payload, WebSocketMessageType type, CancellationToken cancellationToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_sendTimeout);
            try
            {
                await _socket.SendAsync(new ArraySegment<byte>(payload), type, true, timeout.Token);
            }
            catch (Exception) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                Drop();
                throw;
            }
        }

        private void Drop()
        {
            if (Interlocked.Exchange(ref _dropped, 1) != 0) return;

            AppLog.Warning($"Viewer disconnected: it did not take a message within {_sendTimeout.TotalSeconds:0.#} s.");
            _socket.Abort();
        }

        public void Dispose()
        {
            _socket.Dispose();
        }
    }
}
