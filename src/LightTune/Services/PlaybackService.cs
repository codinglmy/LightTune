using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace LightTune.Services
{
    public sealed class PlaybackService
    {
        private static readonly PlaybackService _instance = new PlaybackService();

        private MediaElement _media;
        private DispatcherTimer _timer;
        private TimeSpan _pendingSeek = TimeSpan.Zero;
        private bool _pendingPlay;
        private bool _opened;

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
        }

        public void Attach(MediaElement media)
        {
            if (_media != null || media == null) return;
            _media = media;
            _media.LoadedBehavior = MediaState.Manual;
            _media.UnloadedBehavior = MediaState.Manual;
            _media.MediaOpened += Media_MediaOpened;
            _media.MediaEnded += Media_MediaEnded;
            _media.MediaFailed += Media_MediaFailed;

            _timer = new DispatcherTimer(DispatcherPriority.Normal)
            {
                Interval = TimeSpan.FromMilliseconds(250)
            };
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }

        private void Media_MediaOpened(object sender, RoutedEventArgs e)
        {
            _opened = true;
            Ended = false;
            if (_pendingSeek > TimeSpan.Zero)
            {
                // 断点不能超过媒体实际时长，否则赋值抛异常被吞掉、播放从 0 开始但 UI 仍显示越界值。
                TimeSpan max = Duration > TimeSpan.Zero ? Duration : _pendingSeek;
                try { _media.Position = _pendingSeek > max ? max : _pendingSeek; } catch { }
                _pendingSeek = TimeSpan.Zero;
            }
            PositionChanged?.Invoke(_media.Position, Duration);
            if (_pendingPlay)
            {
                _pendingPlay = false;
                Play();
            }
        }

        private void Media_MediaEnded(object sender, RoutedEventArgs e)
        {
            IsPlaying = false;
            Ended = true;
            PlaybackStateChanged?.Invoke(false);
            MediaEnded?.Invoke();
        }

        private void Media_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            IsPlaying = false;
            PlaybackStateChanged?.Invoke(false);
            MediaFailed?.Invoke(e.ErrorException?.Message ?? "Unknown media error");
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_media == null || !_opened) return;
            PositionChanged?.Invoke(_media.Position, Duration);
        }

        public TimeSpan Duration
        {
            get
            {
                if (_media == null || !_media.NaturalDuration.HasTimeSpan) return TimeSpan.Zero;
                return _media.NaturalDuration.TimeSpan;
            }
        }

        public TimeSpan Position
        {
            get
            {
                try { return _media == null ? TimeSpan.Zero : _media.Position; }
                catch { return TimeSpan.Zero; }
            }
        }

        public void Open(string filePath, TimeSpan startAt, bool autoPlay)
        {
            if (_media == null || string.IsNullOrEmpty(filePath)) return;
            var uri = new Uri(filePath, UriKind.Absolute);
            bool sameSource = _media.Source != null && _media.Source.Equals(uri);

            _opened = false;
            Ended = false;
            _pendingSeek = startAt < TimeSpan.Zero ? TimeSpan.Zero : startAt;
            _pendingPlay = autoPlay;
            IsPlaying = false;

            // 对同一 URI 重复赋值不会触发 MediaOpened（例如双击当前曲目），先清空再赋值强制重开。
            if (sameSource) _media.Source = null;
            _media.Source = uri;

            // 必须在切源之后才通知暂停：否则 ViewModel 会用「新曲目 Id + 旧媒体进度」错误保存断点。
            // 切源完成后媒体进度已归零，此时 SavePosition 读到 0 不会写库。
            PlaybackStateChanged?.Invoke(false);

            // 首次启动时媒体管线尚未就绪，MediaOpened 可能不会及时到达；
            // 这里主动发起一次播放，事件到达后再由 Media_MediaOpened 兜底。
            if (autoPlay) Play();
        }

        public void Play()
        {
            if (_media == null || _media.Source == null) return;
            Ended = false;
            try { _media.Play(); } catch { return; }
            IsPlaying = true;
            PlaybackStateChanged?.Invoke(true);
        }

        public void Pause()
        {
            if (_media == null) return;
            try { _media.Pause(); } catch { }
            IsPlaying = false;
            PlaybackStateChanged?.Invoke(false);
        }

        public void Seek(TimeSpan position)
        {
            if (_media == null) return;
            Ended = false;
            if (!_opened)
            {
                _pendingSeek = position;
                return;
            }
            try
            {
                TimeSpan max = Duration > TimeSpan.Zero ? Duration : position;
                _media.Position = position > max ? max : position;
            }
            catch { }
        }

        public void SetVolume(double percent)
        {
            if (_media == null) return;
            double value = Math.Max(0, Math.Min(100, percent)) / 100.0;
            _media.Volume = value;
            _media.IsMuted = value <= 0;
        }
    }
}
