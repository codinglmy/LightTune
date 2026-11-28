using System;
using System.IO;
using System.Windows.Threading;
using LibVLCSharp.Shared;

namespace LightTune.Services
{
    /// <summary>
    /// 基于 libVLC 的播放服务：自带解码器，不依赖 Windows Media Player / 媒体功能包。
    /// 对外接口保持与原 MediaElement 版本一致，ViewModel 无需感知播放内核变化。
    /// </summary>
    public sealed class PlaybackService : IDisposable
    {
        private static readonly PlaybackService _instance = new PlaybackService();

        private readonly Dispatcher _dispatcher;
        private LibVLC _libVlc;
        private MediaPlayer _player;
        private Media _media;
        private DispatcherTimer _timer;
        private TimeSpan _pendingSeek = TimeSpan.Zero;
        private bool _opened;
        private bool _initialized;
        private bool _disposed;

        public static PlaybackService Instance => _instance;

        public bool IsPlaying { get; private set; }

        /// <summary>媒体是否已自然播放结束。ViewModel 据此把进度写 0，而不是写成整首时长。</summary>
        public bool Ended { get; private set; }

        public event Action<TimeSpan, TimeSpan> PositionChanged;
        public event Action<bool> PlaybackStateChanged;
        public event Action MediaEnded;
        public event Action<string> MediaFailed;

        private PlaybackService()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
        }

        public void Attach()
        {
            if (_initialized || _disposed) return;

            try
            {
                Core.Initialize(GetNativeDirectory());
                _libVlc = new LibVLC(new[]
                {
                    "--no-video",
                    "--no-osd",
                    "--quiet",
                    "--no-plugins-cache",
                    "--no-metadata-network-access"
                });
                _player = new MediaPlayer(_libVlc);
                _player.Playing += Player_Playing;
                _player.EndReached += Player_EndReached;
                _player.EncounteredError += Player_EncounteredError;

                _timer = new DispatcherTimer(DispatcherPriority.Normal)
                {
                    Interval = TimeSpan.FromMilliseconds(250)
                };
                _timer.Tick += Timer_Tick;
                _timer.Start();

                _initialized = true;
            }
            catch (Exception ex)
            {
                MediaFailed?.Invoke("libVLC 初始化失败：" + ex.Message);
            }
        }

        /// <summary>NuGet 构建目标会把原生库放到 libvlc\win-x86 或 libvlc\win-x64。</summary>
        private static string GetNativeDirectory()
        {
            string arch = IntPtr.Size == 8 ? "win-x64" : "win-x86";
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "libvlc", arch);
            return Directory.Exists(path) ? path : AppDomain.CurrentDomain.BaseDirectory;
        }

        private void Player_Playing(object sender, EventArgs e)
        {
            InvokeOnUi(() =>
            {
                _opened = true;
                Ended = false;
                ApplyPendingSeekIfPossible();
            });
        }

        private void Player_EndReached(object sender, EventArgs e)
        {
            InvokeOnUi(() =>
            {
                IsPlaying = false;
                Ended = true;
                PlaybackStateChanged?.Invoke(false);
                MediaEnded?.Invoke();
            });
        }

        private void Player_EncounteredError(object sender, EventArgs e)
        {
            InvokeOnUi(() =>
            {
                IsPlaying = false;
                PlaybackStateChanged?.Invoke(false);
                MediaFailed?.Invoke("媒体解码失败");
            });
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_player == null) return;
            ApplyPendingSeekIfPossible();
            if (!_opened && SafeGetLength() > 0) _opened = true;
            PositionChanged?.Invoke(Position, Duration);
        }

        private void InvokeOnUi(Action action)
        {
            if (_dispatcher.CheckAccess()) action();
            else _dispatcher.BeginInvoke(action);
        }

        private long SafeGetLength()
        {
            try { return _player == null ? 0 : _player.Length; }
            catch { return 0; }
        }

        private void ApplyPendingSeekIfPossible()
        {
            if (_player == null || _pendingSeek <= TimeSpan.Zero) return;
            long length = SafeGetLength();
            if (length <= 0) return;

            long target = (long)_pendingSeek.TotalMilliseconds;
            if (target < 0) target = 0;
            if (target > length) target = length;

            try { _player.Time = target; }
            catch { }
            _pendingSeek = TimeSpan.Zero;
        }

        public TimeSpan Duration
        {
            get
            {
                long length = SafeGetLength();
                return length > 0 ? TimeSpan.FromMilliseconds(length) : TimeSpan.Zero;
            }
        }

        public TimeSpan Position
        {
            get
            {
                if (_player == null) return TimeSpan.Zero;
                try
                {
                    long time = _player.Time;
                    if (time < 0) return TimeSpan.Zero;
                    long length = SafeGetLength();
                    if (length > 0 && time > length) time = length;
                    return TimeSpan.FromMilliseconds(time);
                }
                catch { return TimeSpan.Zero; }
            }
        }

        public void Open(string filePath, TimeSpan startAt, bool autoPlay)
        {
            if (_player == null) Attach();
            if (_player == null || string.IsNullOrEmpty(filePath)) return;

            if (!File.Exists(filePath))
            {
                IsPlaying = false;
                PlaybackStateChanged?.Invoke(false);
                MediaFailed?.Invoke("找不到媒体文件：" + filePath);
                return;
            }

            Media media;
            try
            {
                media = new Media(_libVlc, filePath, FromType.FromPath, null);
            }
            catch (Exception ex)
            {
                IsPlaying = false;
                PlaybackStateChanged?.Invoke(false);
                MediaFailed?.Invoke(ex.Message);
                return;
            }

            try
            {
                // Stop 是同步的：先停旧媒体再替换 Media，避免上一首进度被写进新曲目。
                // Media setter 会释放旧 Media，因此先换引用再释放旧对象，避免对仍挂载的对象释放。
                _player.Stop();
                Media previous = _media;
                _media = media;
                _player.Media = _media;
                previous?.Dispose();
            }
            catch (Exception ex)
            {
                media.Dispose();
                IsPlaying = false;
                PlaybackStateChanged?.Invoke(false);
                MediaFailed?.Invoke(ex.Message);
                return;
            }

            _opened = false;
            Ended = false;
            _pendingSeek = startAt < TimeSpan.Zero ? TimeSpan.Zero : startAt;
            IsPlaying = false;

            // 与旧实现一致：切源完成后才通知暂停，防止 ViewModel 用新曲目 Id + 旧进度写库。
            PlaybackStateChanged?.Invoke(false);
            if (autoPlay) Play();
        }

        public void Play()
        {
            if (_player == null || _media == null) return;
            if (Ended)
            {
                try { _player.Time = 0; }
                catch { }
            }
            Ended = false;
            try
            {
                // libvlc 的 Play 对「已启动但暂停」状态无效，恢复必须用 SetPause(false)。
                if (_player.State == VLCState.Paused) _player.SetPause(false);
                else _player.Play();
                IsPlaying = true;
                PlaybackStateChanged?.Invoke(true);
            }
            catch (Exception ex)
            {
                IsPlaying = false;
                PlaybackStateChanged?.Invoke(false);
                MediaFailed?.Invoke(ex.Message);
            }
        }

        public void Pause()
        {
            if (_player == null) return;
            try { _player.SetPause(true); }
            catch { }
            IsPlaying = false;
            PlaybackStateChanged?.Invoke(false);
        }

        public void Seek(TimeSpan position)
        {
            if (_player == null) return;
            Ended = false;
            if (!_opened || SafeGetLength() <= 0)
            {
                _pendingSeek = position < TimeSpan.Zero ? TimeSpan.Zero : position;
                return;
            }

            long target = (long)position.TotalMilliseconds;
            if (target < 0) target = 0;
            long length = SafeGetLength();
            if (length > 0 && target > length) target = length;
            try { _player.Time = target; }
            catch { }
        }

        public void SetVolume(double percent)
        {
            if (_player == null) return;
            int value = (int)Math.Round(Math.Max(0, Math.Min(100, percent)));
            try
            {
                _player.Volume = value;
                _player.Mute = value == 0;
            }
            catch { }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _timer?.Stop();
            if (_player != null)
            {
                _player.Playing -= Player_Playing;
                _player.EndReached -= Player_EndReached;
                _player.EncounteredError -= Player_EncounteredError;
                try { _player.Stop(); } catch { }
                try { _player.Dispose(); } catch { }
                _player = null;
            }
            try { _media?.Dispose(); } catch { }
            _media = null;
            try { _libVlc?.Dispose(); } catch { }
            _libVlc = null;
            _initialized = false;
        }
    }
}
