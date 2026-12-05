using CodescoveryCaptureManager.Domain.Diagnostics;
using System;
using System.Diagnostics;
using System.Threading;
using SharpDX.Direct3D11;
using CodescoveryCaptureManager.Domain.Interfaces;

namespace CodescoveryCaptureManager.Domain.Streaming
{
    internal sealed class VideoStreamService : IVideoStream, IDisposable
    {
        private const int FramesPerSecond = 60;
        private const int MaxFramesPerSecond = 120;
        private const int MaxDimension = 4096;
        private const double BitsPerPixel = 0.12;
        private const int MinBitrate = 4_000_000;
        private const int MaxBitrate = 40_000_000;
        private static readonly long MinFrameTicks = Stopwatch.Frequency / (MaxFramesPerSecond + 5);
        private static readonly TimeSpan StillCheckPeriod = TimeSpan.FromMilliseconds(50);

        private readonly object _gate = new object();
        private readonly TimeProvider _timeProvider;
        private readonly StillFrameScheduler _still;
        private int _viewers;
        private int _localViewers;
        private int _remoteViewers;
        private volatile bool _showingPicture;
        private long _lastFrameTicks;
        private bool _failed;
        private IntPtr _deviceHandle;
        private Nv12Converter _converter;
        private H264Encoder _encoder;
        private int _sourceWidth;
        private int _sourceHeight;
        private int _encodedWidth;
        private int _encodedHeight;
        private long _encodedFrames;

        // Copy of the last captured frame (GPU only), so a still window can be encoded again: Windows Graphics Capture
        // sends nothing while the content does not change. Released on capture stop (also pause) and device loss.
        private Texture2D _held;
        private Device _heldDevice;
        private int _heldContentWidth;
        private int _heldContentHeight;
        private ITimer _stillTimer;

        public VideoStreamService() : this(TimeProvider.System)
        {
        }

        internal VideoStreamService(TimeProvider timeProvider)
        {
            _timeProvider = timeProvider ?? TimeProvider.System;
            _still = new StillFrameScheduler(_timeProvider.TimestampFrequency);
        }

        public event Action<EncodedFrame> FrameEncoded;

        public VideoStreamStats Stats
        {
            get
            {
                lock (_gate)
                {
                    return _encoder == null
                        ? VideoStreamStats.Idle
                        : new VideoStreamStats(true, _encodedWidth, _encodedHeight, _encoder.IsHardware, Interlocked.Read(ref _encodedFrames));
                }
            }
        }

        public void SetViewerCount(int viewers)
        {
            lock (_gate)
            {
                _localViewers = Math.Max(0, viewers);
                ApplyViewerCount();
            }
        }

        public void SetRemoteViewerCount(int viewers)
        {
            lock (_gate)
            {
                _remoteViewers = Math.Max(0, viewers);
                ApplyViewerCount();
            }
        }

        private void ApplyViewerCount()
        {
            _viewers = _localViewers + _remoteViewers;
            _failed = false;
            if (_viewers == 0)
            {
                DisposePipeline();
                StopStillTimer();
                _still.Reset();
            }
            else
            {
                _stillTimer ??= _timeProvider.CreateTimer(_ => OnStillTick(), null, StillCheckPeriod, StillCheckPeriod);
            }
        }

        public void RequestKeyFrame()
        {
            lock (_gate)
            {
                _encoder?.RequestKeyFrame();
                _still.KeyFrameRequested(_timeProvider.GetTimestamp());
            }
        }

        public bool IsShowingPicture => _showingPicture;

        public void OnFrame(Texture2D frame, int contentWidth, int contentHeight)
        {
            _showingPicture = true;
            lock (_gate)
            {
                Hold(frame, contentWidth, contentHeight);
                if (_viewers == 0 || _failed || IsTooSoon()) return;
                if (!EnsurePipeline(frame.Device, contentWidth, contentHeight)) return;

                var nv12 = _converter.Convert(frame, contentWidth, contentHeight);
                _encoder.Submit(nv12);
                _still.FrameArrived(_timeProvider.GetTimestamp());
            }
        }

        public void OnCaptureStopped()
        {
            _showingPicture = false;
            lock (_gate)
            {
                ReleaseHeld();
                DisposePipeline();
            }
        }

        /// <summary>Timer thread: encodes the held frame again as a key frame when <see cref="StillFrameScheduler"/> says so.</summary>
        private void OnStillTick()
        {
            lock (_gate)
            {
                var now = _timeProvider.GetTimestamp();
                if (_failed || !_showingPicture) return;
                if (!_still.IsDue(now, _held != null, _viewers, _remoteViewers)) return;

                try
                {
                    if (!EnsurePipeline(_heldDevice, _heldContentWidth, _heldContentHeight)) return;
                    var nv12 = _converter.Convert(_held, _heldContentWidth, _heldContentHeight);
                    _encoder.RequestKeyFrame();
                    _encoder.Submit(nv12);
                    _still.Repeated(now);
                }
                catch (Exception ex)
                {
                    // Device lost or removed: drop the held frame; the next captured frame starts over.
                    AppLog.Error("Still frame repeat failed.", ex);
                    ReleaseHeld();
                    DisposePipeline();
                }
            }
        }

        private void Hold(Texture2D frame, int contentWidth, int contentHeight)
        {
            try
            {
                var description = frame.Description;
                if (_held == null || !SameShape(_held.Description, description))
                {
                    ReleaseHeld();
                    _heldDevice = frame.Device;
                    _held = new Texture2D(_heldDevice, new Texture2DDescription
                    {
                        Width = description.Width,
                        Height = description.Height,
                        MipLevels = 1,
                        ArraySize = 1,
                        Format = description.Format,
                        SampleDescription = new SharpDX.DXGI.SampleDescription(1, 0),
                        Usage = ResourceUsage.Default,
                        BindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget,
                        CpuAccessFlags = CpuAccessFlags.None,
                        OptionFlags = ResourceOptionFlags.None,
                    });
                }
                _heldDevice.ImmediateContext.CopyResource(frame, _held);
                _heldContentWidth = contentWidth;
                _heldContentHeight = contentHeight;
            }
            catch (Exception ex)
            {
                AppLog.Error("Holding the last frame failed.", ex);
                ReleaseHeld();
            }
        }

        private static bool SameShape(Texture2DDescription held, Texture2DDescription frame) =>
            held.Width == frame.Width && held.Height == frame.Height && held.Format == frame.Format;

        private void ReleaseHeld()
        {
            _held?.Dispose();
            _held = null;
            _heldDevice = null;
            _still.Reset();
        }

        private void StopStillTimer()
        {
            _stillTimer?.Dispose();
            _stillTimer = null;
        }

        private bool IsTooSoon()
        {
            var now = Stopwatch.GetTimestamp();
            if (now - _lastFrameTicks < MinFrameTicks) return true;
            _lastFrameTicks = now;
            return false;
        }

        private bool EnsurePipeline(Device device, int contentWidth, int contentHeight)
        {
            if (_encoder != null && _deviceHandle == device.NativePointer && _sourceWidth == contentWidth && _sourceHeight == contentHeight) return true;

            DisposePipeline();
            try
            {
                CreatePipeline(device, contentWidth, contentHeight);
                return true;
            }
            catch (Exception ex)
            {
                _failed = true;
                DisposePipeline();
                AppLog.Error("Video stream not started.", ex);
                return false;
            }
        }

        private void CreatePipeline(Device device, int contentWidth, int contentHeight)
        {
            var (width, height) = FitEven(contentWidth, contentHeight);
            _deviceHandle = device.NativePointer;
            _sourceWidth = contentWidth;
            _sourceHeight = contentHeight;
            _encodedWidth = width;
            _encodedHeight = height;
            _converter = new Nv12Converter(device, contentWidth, contentHeight, width, height, FramesPerSecond);
            _encoder = H264Encoder.Create(device, width, height, FramesPerSecond, BitrateFor(width, height));
            _encoder.FrameEncoded += OnEncoded;
            AppLog.Info($"Video stream: {width}x{height} {(_encoder.IsHardware ? "hardware" : "software")} H.264.");
        }

        private void OnEncoded(EncodedFrame frame)
        {
            Interlocked.Increment(ref _encodedFrames);
            FrameEncoded?.Invoke(frame);
        }

        private static (int, int) FitEven(int width, int height)
        {
            var scale = Math.Min(1.0, (double)MaxDimension / Math.Max(width, height));
            return (Even((int)(width * scale)), Even((int)(height * scale)));
        }

        private static int Even(int value) => Math.Max(2, value & ~1);

        private static int BitrateFor(int width, int height)
        {
            var bitrate = (int)(width * (double)height * FramesPerSecond * BitsPerPixel);
            return Math.Min(MaxBitrate, Math.Max(MinBitrate, bitrate));
        }

        private void DisposePipeline()
        {
            if (_encoder != null) _encoder.FrameEncoded -= OnEncoded;
            _encoder?.Dispose();
            _converter?.Dispose();
            _encoder = null;
            _converter = null;
            _deviceHandle = IntPtr.Zero;
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _viewers = 0;
                _localViewers = 0;
                _remoteViewers = 0;
                StopStillTimer();
                ReleaseHeld();
                DisposePipeline();
            }
        }
    }
}
