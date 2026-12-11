using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using LightTune.Localization;
using LightTune.Models;
using LightTune.Services;

namespace LightTune.ViewModels
{
    public sealed class MainViewModel : INotifyPropertyChanged
    {
        private readonly ObservableCollection<TrackItem> _tracks = new ObservableCollection<TrackItem>();
        private readonly ObservableCollection<PlaylistItem> _playlists = new ObservableCollection<PlaylistItem>();
        // 当前歌单实际包含的曲目 Id；曲库列表按它过滤，切歌单时重建。
        private HashSet<int> _playlistTrackIds = new HashSet<int>();
        private readonly DispatcherTimer _toastTimer;
        private readonly Dispatcher _dispatcher;

        private MainWindow _window;
        private ICollectionView _tracksView;
        private TrackItem _currentTrack;
        private TrackItem _selectedTrack;
        private int _elapsedSeconds;
        private int _durationSeconds;
        private double _volume = 62;
        private int _playlistIndex;
        private string _searchText = string.Empty;
        private string _toastText = string.Empty;
        private string _mode = "list";
        private string _effect = "vinyl";
        private bool _isPortrait;
        private bool _isPlaying;
        private bool _isSettingsOpen;
        private bool _isCreatingPlaylist;
        private string _newPlaylistName = string.Empty;
        private bool _initializing = true;
        private bool _switchingTrack;
        private int _lastSavedPosition;
        private DateTime _lastSaveTime = DateTime.MinValue;

        public event PropertyChangedEventHandler PropertyChanged;

        public MainViewModel()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); ToastText = string.Empty; };

            PlayPauseCommand = new RelayCommand(_ => TogglePlay());
            PreviousCommand = new RelayCommand(_ => { ShowRippleFromParameter(null); Step(-1); });
            NextCommand = new RelayCommand(_ => { ShowRippleFromParameter(null); Step(1); });
            CycleModeCommand = new RelayCommand(_ => CycleMode());
            ClearSearchCommand = new RelayCommand(_ => SearchText = string.Empty);
            SelectPlaylistCommand = new RelayCommand(p => SelectPlaylist(ToInt(p)));
            PlayTrackCommand = new RelayCommand(p => PlayTrack(p as TrackItem));
            SetLanguageCommand = new RelayCommand(p => SetLanguage(p as string));
            SetEffectCommand = new RelayCommand(p => Effect = p as string ?? "vinyl");
            ToggleSettingsCommand = new RelayCommand(_ => IsSettingsOpen = !IsSettingsOpen);
            ToggleOrientationCommand = new RelayCommand(_ => IsPortrait = !IsPortrait);
            BackCommand = new RelayCommand(_ => _window?.HideDetail());
            ExitCommand = new RelayCommand(_ => ExitApp());
            OpenNewPlaylistCommand = new RelayCommand(_ => OpenNewPlaylist());
            ConfirmNewPlaylistCommand = new RelayCommand(_ => ConfirmNewPlaylist());
            CancelNewPlaylistCommand = new RelayCommand(_ => CancelNewPlaylist());
        }

        public ObservableCollection<TrackItem> Tracks => _tracks;
        public ObservableCollection<PlaylistItem> Playlists => _playlists;
        public ICollectionView TracksView => _tracksView;

        public RelayCommand PlayPauseCommand { get; }
        public RelayCommand PreviousCommand { get; }
        public RelayCommand NextCommand { get; }
        public RelayCommand CycleModeCommand { get; }
        public RelayCommand ClearSearchCommand { get; }
        public RelayCommand SelectPlaylistCommand { get; }
        public RelayCommand PlayTrackCommand { get; }
        public RelayCommand SetLanguageCommand { get; }
        public RelayCommand SetEffectCommand { get; }
        public RelayCommand ToggleSettingsCommand { get; }
        public RelayCommand ToggleOrientationCommand { get; }
        public RelayCommand BackCommand { get; }
        public RelayCommand ExitCommand { get; }
        public RelayCommand OpenNewPlaylistCommand { get; }
        public RelayCommand ConfirmNewPlaylistCommand { get; }
        public RelayCommand CancelNewPlaylistCommand { get; }

        /// <summary>新建歌单输入浮层是否可见。</summary>
        public bool IsCreatingPlaylist
        {
            get => _isCreatingPlaylist;
            set
            {
                if (_isCreatingPlaylist == value) return;
                _isCreatingPlaylist = value;
                Raise(nameof(IsCreatingPlaylist));
            }
        }

        public string NewPlaylistName
        {
            get => _newPlaylistName;
            set
            {
                if (_newPlaylistName == value) return;
                _newPlaylistName = value ?? string.Empty;
                Raise(nameof(NewPlaylistName));
            }
        }

        public TrackItem CurrentTrack
        {
            get => _currentTrack;
            private set
            {
                _currentTrack = value;
                Raise(nameof(CurrentTrack));
                Raise(nameof(CurrentTrackId));
            }
        }

        public int CurrentTrackId => _currentTrack?.Id ?? 0;

        public TrackItem SelectedTrack
        {
            get => _selectedTrack;
            set
            {
                if (_selectedTrack != null) _selectedTrack.IsSelected = false;
                _selectedTrack = value;
                if (_selectedTrack != null) _selectedTrack.IsSelected = true;
                Raise(nameof(SelectedTrack));
            }
        }

        public bool IsPlaying
        {
            get => _isPlaying;
            private set
            {
                if (_isPlaying == value) return;
                _isPlaying = value;
                Raise(nameof(IsPlaying));
                Raise(nameof(PlayPauseTooltip));
            }
        }

        public int ElapsedSeconds
        {
            get => _elapsedSeconds;
            set
            {
                if (_elapsedSeconds == value) return;
                _elapsedSeconds = Math.Max(0, value);
                Raise(nameof(ElapsedSeconds));
                Raise(nameof(ElapsedText));
            }
        }

        public int DurationSeconds
        {
            get => _durationSeconds;
            private set
            {
                if (_durationSeconds == value) return;
                _durationSeconds = Math.Max(0, value);
                Raise(nameof(DurationSeconds));
                Raise(nameof(DurationText));
            }
        }

        public string ElapsedText => FormatTime(_elapsedSeconds);

        public string DurationText => FormatTime(_durationSeconds);

        private static string FormatTime(int seconds)
        {
            int value = Math.Max(0, seconds);
            return (value / 60) + ":" + (value % 60).ToString("00");
        }

        public double Volume
        {
            get => _volume;
            set
            {
                double v = Math.Max(0, Math.Min(100, value));
                if (Math.Abs(_volume - v) < 0.01) return;
                _volume = v;
                Raise(nameof(Volume));
                Raise(nameof(VolumeText));
                PlaybackService.Instance.SetVolume(v);
                if (!_initializing) DatabaseService.Instance.SetSetting("Volume", v.ToString("0", CultureInfo.InvariantCulture));
            }
        }

        public string VolumeText => Math.Round(_volume) + "%";

        /// <summary>用户正在拖动进度条时为 true，此时不要用播放器的实际位置覆盖拖动预览值。</summary>
        public bool IsSeeking { get; set; }

        public int PlaylistIndex
        {
            get => _playlistIndex;
            set
            {
                int next = value < 0 ? -1 : Math.Min(value, _playlists.Count - 1);
                if (_playlistIndex == next) return;
                _playlistIndex = next;
                Raise(nameof(PlaylistIndex));
                Raise(nameof(LibraryTitle));
                Raise(nameof(LibraryCountText));
                LoadCurrentPlaylistTracks();
                if (!_initializing) DatabaseService.Instance.SetSetting("PlaylistIndex", _playlistIndex.ToString(CultureInfo.InvariantCulture));
            }
        }

        public string LibraryTitle => _playlistIndex >= 0 && _playlistIndex < _playlists.Count
            ? _playlists[_playlistIndex].DisplayName
            : Strings.Instance.NoPlaylist;

        public string LibraryCountText =>
            (_playlistIndex >= 0 && _playlistIndex < _playlists.Count ? _playlists[_playlistIndex].ItemCount : 0)
            + " " + Strings.Instance.TracksUnit;

        /// <summary>切换歌单后按实际关联重建可见曲目集合。</summary>
        private void LoadCurrentPlaylistTracks()
        {
            _playlistTrackIds = _playlistIndex >= 0 && _playlistIndex < _playlists.Count
                ? new HashSet<int>(DatabaseService.Instance.GetPlaylistTrackIds(_playlists[_playlistIndex].Id))
                : new HashSet<int>();
            RefreshVisibleTracks();
        }

        /// <summary>按当前歌单重新编号可见曲目（从 1 开始），再刷新列表。</summary>
        private void RefreshVisibleTracks()
        {
            int number = 1;
            foreach (TrackItem track in _tracks)
            {
                if (_playlistTrackIds.Contains(track.Id)) track.Index = number++;
            }
            _tracksView?.Refresh();
        }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText == value) return;
                _searchText = value ?? string.Empty;
                Raise(nameof(SearchText));
                RefreshVisibleTracks();
            }
        }

        public string ToastText
        {
            get => _toastText;
            set
            {
                _toastText = value ?? string.Empty;
                Raise(nameof(ToastText));
                if (!string.IsNullOrEmpty(_toastText))
                {
                    // 普通提示一闪而过；缺少系统播放组件这类提示要留够阅读时间。
                    _toastTimer.Interval = _toastText.Length > 24
                        ? TimeSpan.FromSeconds(5)
                        : TimeSpan.FromMilliseconds(1200);
                    _toastTimer.Stop();
                    _toastTimer.Start();
                }
            }
        }

        public string Mode
        {
            get => _mode;
            private set
            {
                _mode = value;
                Raise(nameof(Mode));
                Raise(nameof(ModeTooltip));
                if (!_initializing) DatabaseService.Instance.SetSetting("Mode", _mode);
            }
        }

        public string ModeTooltip
        {
            get
            {
                switch (_mode)
                {
                    case "single": return Strings.Instance.ModeSingle;
                    case "shuffle": return Strings.Instance.ModeShuffle;
                    default: return Strings.Instance.ModeList;
                }
            }
        }

        public string Effect
        {
            get => _effect;
            set
            {
                if (_effect == value) return;
                _effect = value;
                Raise(nameof(Effect));
                if (!_initializing) DatabaseService.Instance.SetSetting("Effect", _effect);
            }
        }

        public bool IsPortrait
        {
            get => _isPortrait;
            set
            {
                if (_isPortrait == value) return;
                _isPortrait = value;
                Raise(nameof(IsPortrait));
                Raise(nameof(OrientationIconKey));
                Raise(nameof(OrientationTooltip));
                Raise(nameof(SpectrumPadding));
                ApplyOrientation();
                if (!_initializing) DatabaseService.Instance.SetSetting("Portrait", _isPortrait ? "1" : "0");
            }
        }

        public string OrientationIconKey => _isPortrait ? "Icon.Landscape" : "Icon.Portrait";

        public string OrientationTooltip => _isPortrait ? Strings.Instance.ToLandscape : Strings.Instance.ToPortrait;

        public string PlayPauseIconKey => _isPlaying ? "Icon.Pause" : "Icon.Play";

        public string PlayPauseTooltip => _isPlaying ? Strings.Instance.Pause : Strings.Instance.Play;

        public Thickness SpectrumPadding => _isPortrait ? new Thickness(17) : new Thickness(34);

        public bool IsSettingsOpen
        {
            get => _isSettingsOpen;
            set
            {
                if (_isSettingsOpen == value) return;
                _isSettingsOpen = value;
                Raise(nameof(IsSettingsOpen));
            }
        }

        public bool IsDarkTheme
        {
            get => ThemeService.Instance.IsDark;
            set
            {
                ThemeService.Instance.SetTheme(value);
                DatabaseService.Instance.SetSetting("Theme", value ? "dark" : "light");
                Raise(nameof(IsDarkTheme));
            }
        }

        public bool AutoPlayOnStartup
        {
            get => _autoPlayOnStartup;
            set
            {
                _autoPlayOnStartup = value;
                Raise(nameof(AutoPlayOnStartup));
                if (!_initializing) DatabaseService.Instance.SetSetting("AutoPlay", value ? "1" : "0");
            }
        }
        private bool _autoPlayOnStartup = true;

        public bool KeepPlayingInBackground
        {
            get => _keepPlayingInBackground;
            set
            {
                _keepPlayingInBackground = value;
                Raise(nameof(KeepPlayingInBackground));
                if (!_initializing) DatabaseService.Instance.SetSetting("BackgroundPlay", value ? "1" : "0");
            }
        }
        private bool _keepPlayingInBackground = true;

        public bool IsChinese
        {
            get => Strings.Instance.Lang == "zh";
            set { if (value) SetLanguage("zh"); }
        }

        public bool IsEnglish
        {
            get => Strings.Instance.Lang == "en";
            set { if (value) SetLanguage("en"); }
        }

        public void Initialize(Window window)
        {
            _window = window as MainWindow;

            string folder = LibraryScanner.ResolveMusicFolder(DatabaseService.Instance);
            foreach (var track in LibraryScanner.Scan(folder, DatabaseService.Instance))
                _tracks.Add(track);

            // 拖入曲库的文件可能位于 music 目录之外：启动时从数据库补回，且只补仍然存在的路径。
            var removedPaths = new HashSet<string>(DatabaseService.Instance.LoadRemovedPaths(), StringComparer.OrdinalIgnoreCase);
            foreach (var record in DatabaseService.Instance.LoadTracks())
            {
                if (!File.Exists(record.FilePath)) continue;
                if (removedPaths.Contains(record.FilePath)) continue;
                if (_tracks.Any(t => string.Equals(t.FilePath, record.FilePath, StringComparison.OrdinalIgnoreCase))) continue;
                _tracks.Add(new TrackItem
                {
                    Id = record.Id,
                    Index = _tracks.Count + 1,
                    FilePath = record.FilePath,
                    Title = record.Title,
                    DurationSeconds = record.DurationSeconds
                });
            }
            foreach (var record in DatabaseService.Instance.LoadPlaylists())
            {
                _playlists.Add(new PlaylistItem
                {
                    Id = record.Id,
                    Key = record.Key,
                    NameZh = record.NameZh,
                    NameEn = record.NameEn,
                    ItemCount = DatabaseService.Instance.GetPlaylistTrackCount(record.Id)
                });
            }
            SeedDefaultPlaylist();

            _tracksView = CollectionViewSource.GetDefaultView(_tracks);
            _tracksView.Filter = o => o is TrackItem t &&
                _playlistTrackIds.Contains(t.Id) &&
                (string.IsNullOrEmpty(_searchText) || t.Title.IndexOf(_searchText, StringComparison.OrdinalIgnoreCase) >= 0);

            var db = DatabaseService.Instance;
            _playlistIndex = _playlists.Count == 0
                ? -1
                : ParseInt(db.GetSetting("PlaylistIndex", "0"), 0, _playlists.Count - 1);
            LoadCurrentPlaylistTracks();
            _volume = ParseDouble(db.GetSetting("Volume", "62"), 62);
            _mode = NormalizeMode(db.GetSetting("Mode", "list"));
            _effect = db.GetSetting("Effect", "vinyl") == "spectrum" ? "spectrum" : "vinyl";
            _isPortrait = db.GetSetting("Portrait", "0") == "1";
            _autoPlayOnStartup = db.GetSetting("AutoPlay", "1") == "1";
            _keepPlayingInBackground = db.GetSetting("BackgroundPlay", "1") == "1";

            Strings.Instance.PropertyChanged += Strings_PropertyChanged;
            PlaybackService.Instance.PositionChanged += OnPositionChanged;
            PlaybackService.Instance.PlaybackStateChanged += OnPlaybackStateChanged;
            PlaybackService.Instance.MediaEnded += OnMediaEnded;
            PlaybackService.Instance.MediaFailed += OnMediaFailed;

            if (_window != null)
            {
                PlaybackService.Instance.Attach();
                TrayService.Instance.Initialize(_window, TogglePlay, ExitApp);
            }

            PlaybackService.Instance.SetVolume(_volume);
            ApplyOrientation();

            _initializing = false;
            RaiseAllLocalized();
            Raise(nameof(PlaylistIndex));
            Raise(nameof(Volume));
            Raise(nameof(VolumeText));
            Raise(nameof(Mode));
            Raise(nameof(Effect));
            Raise(nameof(IsPortrait));
            Raise(nameof(OrientationIconKey));
            Raise(nameof(OrientationTooltip));
            Raise(nameof(SpectrumPadding));
            Raise(nameof(IsDarkTheme));
            Raise(nameof(AutoPlayOnStartup));
            Raise(nameof(KeepPlayingInBackground));
            Raise(nameof(CurrentTrack));

            if (_autoPlayOnStartup) RestoreLastPlayback();
        }

        private void Strings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            foreach (var playlist in _playlists) playlist.Refresh();
            RaiseAllLocalized();
        }

        private void RaiseAllLocalized()
        {
            Raise(nameof(LibraryTitle));
            Raise(nameof(LibraryCountText));
            Raise(nameof(ModeTooltip));
            Raise(nameof(PlayPauseTooltip));
            Raise(nameof(OrientationTooltip));
            Raise(nameof(IsChinese));
            Raise(nameof(IsEnglish));
        }

        private void OnPositionChanged(TimeSpan position, TimeSpan duration)
        {
            // 拖动进度条期间完全交给用户操作，避免 250ms 定时器把显示值拉回真实播放位置。
            if (IsSeeking) return;
            ElapsedSeconds = (int)position.TotalSeconds;

            if (duration.TotalSeconds > 0 && CurrentTrack != null)
            {
                int seconds = (int)Math.Round(duration.TotalSeconds);
                if (DurationSeconds != seconds)
                {
                    DurationSeconds = seconds;
                    if (Math.Abs(CurrentTrack.DurationSeconds - seconds) > 1)
                    {
                        CurrentTrack.DurationSeconds = seconds;
                        DatabaseService.Instance.UpdateDuration(CurrentTrack.Id, seconds);
                    }
                    CurrentTrack.Refresh();
                }
            }

            if (IsPlaying && Math.Abs(ElapsedSeconds - _lastSavedPosition) >= 5)
                SavePosition();
        }

        private void OnPlaybackStateChanged(bool playing)
        {
            IsPlaying = playing;
            if (!playing) SavePosition();
        }

        private void OnMediaEnded()
        {
            if (Mode == "single")
            {
                PlaybackService.Instance.Seek(TimeSpan.Zero);
                PlaybackService.Instance.Play();
            }
            else
            {
                Step(1);
            }
        }

        private void OnMediaFailed(string error)
        {
            ToastText = IsMediaEngineMissing(error)
                ? Strings.Instance.MediaEngineMissing
                : Strings.Instance.MediaErrorPrefix + (error ?? string.Empty);
        }

        /// <summary>
        /// libVLC 原生库缺失或加载失败时，给出可操作的中文/英文提示。
        /// </summary>
        private static bool IsMediaEngineMissing(string error)
        {
            if (string.IsNullOrEmpty(error)) return false;
            return error.IndexOf("libVLC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   error.IndexOf("libvlc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   error.IndexOf("DllNotFound", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RestoreLastPlayback()
        {
            var db = DatabaseService.Instance;
            int id = ParseInt(db.GetSetting("LastTrackId", "0"), 0, int.MaxValue);
            if (id <= 0) return;

            var track = _tracks.FirstOrDefault(t => t.Id == id);
            if (track == null || !System.IO.File.Exists(track.FilePath)) return;

            double position = ParseDouble(db.GetSetting("LastPosition", "0"), 0);
            // 断点不能超过实际时长，避免文件被替换后续播位置越界、播放从 0 开始却显示错误进度。
            if (track.DurationSeconds > 0 && position > track.DurationSeconds)
                position = track.DurationSeconds;

            _switchingTrack = true;
            SetCurrentTrack(track);
            ElapsedSeconds = (int)position;
            _lastSavedPosition = ElapsedSeconds;
            PlaybackService.Instance.Open(track.FilePath, TimeSpan.FromSeconds(position), true);
            _switchingTrack = false;
        }

        private void SetCurrentTrack(TrackItem track)
        {
            if (CurrentTrack != null) CurrentTrack.IsCurrent = false;
            CurrentTrack = track;
            if (track == null) return;
            track.IsCurrent = true;
            SelectedTrack = track;
            DurationSeconds = track.DurationSeconds > 0 ? (int)Math.Round(track.DurationSeconds) : 0;
        }

        private void PlayTrack(TrackItem track)
        {
            if (track == null) return;
            SavePosition();
            SetCurrentTrack(track);
            ElapsedSeconds = 0;
            _lastSavedPosition = 0;
            DatabaseService.Instance.RecordPlayed(track.Id, 0);
            DatabaseService.Instance.SetSetting("LastTrackId", track.Id.ToString(CultureInfo.InvariantCulture));
            _switchingTrack = true;
            PlaybackService.Instance.Open(track.FilePath, TimeSpan.Zero, true);
            _switchingTrack = false;
        }

        /// <summary>
        /// 首次发现本地音乐时把它们放进「默认曲库」，避免把文件拷进 music 目录后界面仍是空的。
        /// 只有实际写入过才打标记，用户从歌单移除的曲目不会被反复加回。
        /// </summary>
        private void SeedDefaultPlaylist()
        {
            var db = DatabaseService.Instance;
            if (db.GetSetting("DefaultSeeded", "0") == "1") return;

            PlaylistItem def = _playlists.FirstOrDefault(p => p.Key == "default");
            if (def == null) return;

            int added = 0;
            foreach (var track in _tracks)
            {
                if (!db.AddTrackToPlaylist(def.Id, track.Id)) continue;
                added++;
                def.ItemCount++;
            }
            def.Refresh();
            if (added > 0) db.SetSetting("DefaultSeeded", "1");
        }

        /// <summary>当前歌单（含搜索过滤）里可见的曲目，播放/切歌只在这个范围内进行。</summary>
        private List<TrackItem> VisibleTracks()
        {
            return _tracksView?.Cast<TrackItem>().ToList() ?? new List<TrackItem>();
        }

        private void TogglePlay()
        {
            if (CurrentTrack == null)
            {
                var visible = VisibleTracks();
                if (visible.Count > 0) PlayTrack(visible[0]);
                return;
            }

            if (PlaybackService.Instance.IsPlaying)
                PlaybackService.Instance.Pause();
            else
                PlaybackService.Instance.Play();
        }

        private void Step(int direction)
        {
            var visible = VisibleTracks();
            if (visible.Count == 0) return;
            if (CurrentTrack == null)
            {
                PlayTrack(visible[0]);
                return;
            }

            if (Mode == "single")
            {
                PlaybackService.Instance.Seek(TimeSpan.Zero);
                PlaybackService.Instance.Play();
                return;
            }

            int index = visible.IndexOf(CurrentTrack);
            int next;
            if (Mode == "shuffle")
            {
                if (visible.Count == 1) next = 0;
                else
                {
                    var random = new Random(Guid.NewGuid().GetHashCode());
                    do { next = random.Next(visible.Count); } while (next == index);
                }
            }
            else
            {
                next = (index + direction + visible.Count) % visible.Count;
            }

            PlayTrack(visible[next]);
        }

        private void CycleMode()
        {
            Mode = _mode == "list" ? "single" : _mode == "single" ? "shuffle" : "list";
            ToastText = ModeTooltip;
        }

        public void Seek(int seconds)
        {
            ElapsedSeconds = Math.Max(0, seconds);
            PlaybackService.Instance.Seek(TimeSpan.FromSeconds(ElapsedSeconds));
            // 暂停状态下点击/拖动进度条，跳转后直接从该时间点继续播放。
            if (!PlaybackService.Instance.IsPlaying)
                PlaybackService.Instance.Play();
            SavePosition();
        }

        private void SelectPlaylist(int index)
        {
            if (index < 0 || index >= _playlists.Count) return;
            PlaylistIndex = index;
        }

        /// <summary>切换到指定歌单并立刻播放当前可见列表中的第一首曲目。</summary>
        public void OpenAndPlayPlaylist(PlaylistItem playlist)
        {
            if (playlist == null) return;
            int index = _playlists.IndexOf(playlist);
            if (index < 0) return;

            PlaylistIndex = index;
            var visible = VisibleTracks();
            if (visible.Count > 0) PlayTrack(visible[0]);
        }

        /// <summary>把文件/目录展开并导入曲库，返回所有解析到的曲目（含曲库中原本已存在的）。</summary>
        private List<TrackItem> ImportFiles(IEnumerable<string> paths)
        {
            var files = LibraryScanner.ExpandFiles(paths);
            var result = new List<TrackItem>();
            if (files.Count == 0) return result;

            var db = DatabaseService.Instance;
            var existing = db.LoadTracks();
            foreach (string file in files)
            {
                var track = _tracks.FirstOrDefault(t =>
                    string.Equals(t.FilePath, file, StringComparison.OrdinalIgnoreCase));
                if (track == null)
                {
                    string title = Path.GetFileNameWithoutExtension(file);
                    TrackRecord record = existing.FirstOrDefault(t =>
                        string.Equals(t.FilePath, file, StringComparison.OrdinalIgnoreCase));
                    double duration = record?.DurationSeconds ?? 0;
                    if (duration <= 0) duration = DurationReader.ReadSeconds(file);

                    int id = db.UpsertTrack(file, title, duration);
                    track = new TrackItem
                    {
                        Id = id,
                        Index = _tracks.Count + 1,
                        FilePath = file,
                        Title = title,
                        DurationSeconds = duration
                    };
                    _tracks.Add(track);
                }
                // 用户显式重新加入时，取消移除标记，重启后允许被扫描回来。
                db.UnmarkPathRemoved(file);
                result.Add(track);
            }
            return result;
        }

        /// <summary>把拖入的文件/目录导入曲库并加入当前歌单，返回实际加入当前歌单的数量。</summary>
        public int AddFiles(IEnumerable<string> paths)
        {
            var tracks = ImportFiles(paths);
            if (tracks.Count == 0)
            {
                ToastText = Strings.Instance.DropNoAudio;
                return 0;
            }

            PlaylistItem current = CurrentPlaylist();
            if (current == null)
            {
                ToastText = Strings.Instance.CreatePlaylistFirst;
                return 0;
            }

            int added = 0;
            var db = DatabaseService.Instance;
            foreach (var track in tracks)
            {
                if (!db.AddTrackToPlaylist(current.Id, track.Id)) continue;
                _playlistTrackIds.Add(track.Id);
                added++;
            }
            if (added > 0)
            {
                current.ItemCount += added;
                current.Refresh();
                RefreshVisibleTracks();
            }
            Raise(nameof(LibraryCountText));
            ToastText = added > 0
                ? string.Format(CultureInfo.CurrentCulture, Strings.Instance.DropAddedFormat, added)
                : string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistExistsFormat, current.DisplayName);
            return added;
        }

        private PlaylistItem CurrentPlaylist()
        {
            return _playlistIndex >= 0 && _playlistIndex < _playlists.Count ? _playlists[_playlistIndex] : null;
        }

        /// <summary>把已存在的曲目拖入指定歌单。</summary>
        public void AddTrackToPlaylist(TrackItem track, PlaylistItem playlist)
        {
            if (track == null || playlist == null) return;

            bool added = DatabaseService.Instance.AddTrackToPlaylist(playlist.Id, track.Id);
            if (added)
            {
                playlist.ItemCount++;
                playlist.Refresh();
                if (ReferenceEquals(playlist, CurrentPlaylist()))
                {
                    _playlistTrackIds.Add(track.Id);
                    RefreshVisibleTracks();
                }
                Raise(nameof(LibraryCountText));
                ToastText = string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistAddedFormat, playlist.DisplayName);
            }
            else
            {
                ToastText = string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistExistsFormat, playlist.DisplayName);
            }
        }

        /// <summary>把曲目从当前歌单移动到目标歌单；目标已存在时只提示，不改动来源。</summary>
        public void MoveTrackToPlaylist(TrackItem track, PlaylistItem target)
        {
            if (track == null || target == null) return;
            var db = DatabaseService.Instance;

            // INSERT OR IGNORE 返回 false 即目标歌单中已有该歌曲。
            if (!db.AddTrackToPlaylist(target.Id, track.Id))
            {
                ToastText = string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistExistsFormat, target.DisplayName);
                return;
            }

            PlaylistItem source = CurrentPlaylist();
            if (source != null && source.Id != target.Id)
            {
                db.RemoveTrackFromPlaylist(source.Id, track.Id);
                if (source.ItemCount > 0)
                {
                    source.ItemCount--;
                    source.Refresh();
                }
            }
            // 当前歌单始终是移动来源，移除后立刻从可见列表消失。
            _playlistTrackIds.Remove(track.Id);
            RefreshVisibleTracks();

            target.ItemCount++;
            target.Refresh();
            if (ReferenceEquals(SelectedTrack, track)) SelectedTrack = null;
            Raise(nameof(LibraryCountText));
            ToastText = string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistMovedFormat, target.DisplayName);
        }

        #region 右键菜单：新建 / 添加 / 清空 / 删除 / 移除

        private void OpenNewPlaylist()
        {
            NewPlaylistName = string.Empty;
            IsCreatingPlaylist = true;
        }

        private void CancelNewPlaylist()
        {
            IsCreatingPlaylist = false;
        }

        private void ConfirmNewPlaylist()
        {
            string name = (_newPlaylistName ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                ToastText = Strings.Instance.PlaylistNameEmpty;
                return;
            }

            PlaylistRecord record = DatabaseService.Instance.CreatePlaylist(name);
            _playlists.Add(new PlaylistItem
            {
                Id = record.Id,
                Key = record.Key,
                NameZh = record.NameZh,
                NameEn = record.NameEn,
                ItemCount = 0
            });
            IsCreatingPlaylist = false;
            PlaylistIndex = _playlists.Count - 1;
            ToastText = string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistCreatedFormat, name);
        }

        /// <summary>把选中的文件/目录导入曲库，并加入指定歌单，返回实际加入的数量。</summary>
        public int AddFilesToPlaylist(IEnumerable<string> paths, PlaylistItem playlist)
        {
            if (playlist == null) return 0;

            var tracks = ImportFiles(paths);
            if (tracks.Count == 0)
            {
                ToastText = Strings.Instance.DropNoAudio;
                return 0;
            }

            int newInPlaylist = 0;
            var db = DatabaseService.Instance;
            foreach (var track in tracks)
            {
                if (db.AddTrackToPlaylist(playlist.Id, track.Id)) newInPlaylist++;
            }

            if (newInPlaylist > 0)
            {
                playlist.ItemCount += newInPlaylist;
                playlist.Refresh();
                if (ReferenceEquals(playlist, CurrentPlaylist()))
                {
                    LoadCurrentPlaylistTracks();
                }
            }
            Raise(nameof(LibraryCountText));

            ToastText = newInPlaylist > 0
                ? string.Format(CultureInfo.CurrentCulture, Strings.Instance.SongsAddedToPlaylistFormat,
                    newInPlaylist, playlist.DisplayName)
                : string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistExistsFormat, playlist.DisplayName);
            return newInPlaylist;
        }

        public void ClearPlaylist(PlaylistItem playlist)
        {
            if (playlist == null) return;
            DatabaseService.Instance.ClearPlaylist(playlist.Id);
            playlist.ItemCount = 0;
            playlist.Refresh();
            if (ReferenceEquals(playlist, CurrentPlaylist()))
            {
                LoadCurrentPlaylistTracks();
                SelectedTrack = null;
            }
            Raise(nameof(LibraryCountText));
            ToastText = string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistClearedFormat, playlist.DisplayName);
        }

        public void DeletePlaylist(PlaylistItem playlist)
        {
            if (playlist == null) return;
            int index = _playlists.IndexOf(playlist);
            if (index < 0) return;

            // 先算好删除后要选中的项，避免 ListBox 的 CollectionChanged 先把 SelectedIndex 写回 -1。
            int desired;
            if (_playlists.Count == 1) desired = -1;
            else if (index == _playlistIndex) desired = Math.Min(index, _playlists.Count - 2);
            else if (index < _playlistIndex) desired = _playlistIndex - 1;
            else desired = _playlistIndex;

            string name = playlist.DisplayName;
            DatabaseService.Instance.DeletePlaylist(playlist.Id);
            _playlists.RemoveAt(index);

            _playlistIndex = desired;
            LoadCurrentPlaylistTracks();
            Raise(nameof(PlaylistIndex));
            Raise(nameof(LibraryTitle));
            Raise(nameof(LibraryCountText));
            DatabaseService.Instance.SetSetting("PlaylistIndex", _playlistIndex.ToString(CultureInfo.InvariantCulture));
            ToastText = string.Format(CultureInfo.CurrentCulture, Strings.Instance.PlaylistDeletedFormat, name);
        }

        /// <summary>从当前歌单移除曲目（保留曲库记录与磁盘文件，可再加入其他歌单）。</summary>
        public void RemoveTrackFromLibrary(TrackItem track)
        {
            if (track == null) return;
            PlaylistItem current = CurrentPlaylist();
            if (current == null || !DatabaseService.Instance.RemoveTrackFromPlaylist(current.Id, track.Id)) return;

            _playlistTrackIds.Remove(track.Id);
            if (current.ItemCount > 0)
            {
                current.ItemCount--;
                current.Refresh();
            }
            if (ReferenceEquals(_selectedTrack, track)) SelectedTrack = null;
            RefreshVisibleTracks();
            Raise(nameof(LibraryCountText));
            ToastText = Strings.Instance.TrackRemoved;
        }

        #endregion

        private void SetLanguage(string lang)
        {
            if (string.IsNullOrEmpty(lang)) return;
            if (Strings.Instance.Lang == lang) return;
            Strings.Instance.SetLanguage(lang);
            DatabaseService.Instance.SetSetting("Language", Strings.Instance.Lang);
        }

        private void ApplyOrientation()
        {
            if (_window == null) return;
            Application.Current.Resources["StageSize"] = _isPortrait ? 220d : 254d;
            // 横竖屏瞬间切换、无过渡动画；窗口右边缘固定以保留收缩/扩展的方向感。
            _window.ApplyOrientation(_isPortrait);
        }

        public void SavePosition()
        {
            // 切歌期间 Open 会触发 PlaybackStateChanged(false)，此时旧曲目进度已在 PlayTrack 开头保存过，
            // 必须跳过后续通知，否则会用「旧媒体进度 + 新曲目 Id」覆盖新曲目的断点。
            if (_initializing || _switchingTrack) return;

            // 媒体自然播放结束时 Position 停在结尾，若按此保存，下次启动会从末尾续播（几乎立即结束）。
            // 单曲循环由 OnMediaEnded 重新 Seek(0)+Play，因此这里应记为 0。
            if (PlaybackService.Instance.Ended)
            {
                _lastSavedPosition = 0;
                _lastSaveTime = DateTime.Now;
                DatabaseService.Instance.SetSetting("LastPosition", "0");
                if (CurrentTrack != null)
                    DatabaseService.Instance.UpdatePosition(CurrentTrack.Id, 0);
                return;
            }

            int position = Math.Max(0, (int)PlaybackService.Instance.Position.TotalSeconds);
            if (position < 1) position = ElapsedSeconds;
            double duration = PlaybackService.Instance.Duration.TotalSeconds;
            if (duration > 0 && position > duration) position = (int)duration;

            _lastSavedPosition = position;
            _lastSaveTime = DateTime.Now;
            DatabaseService.Instance.SetSetting("LastPosition", position.ToString(CultureInfo.InvariantCulture));
            if (CurrentTrack != null && position > 0)
                DatabaseService.Instance.UpdatePosition(CurrentTrack.Id, position);
        }

        public void SaveState()
        {
            if (_initializing) return;
            SavePosition();
            if (CurrentTrack != null)
                DatabaseService.Instance.SetSetting("LastTrackId", CurrentTrack.Id.ToString(CultureInfo.InvariantCulture));

            // 记住窗口位置；最大化时 Left/Top 不代表用户摆放的位置，不覆盖上次记录。
            if (_window != null && _window.WindowState != WindowState.Maximized &&
                !double.IsNaN(_window.Left) && !double.IsInfinity(_window.Left) &&
                !double.IsNaN(_window.Top) && !double.IsInfinity(_window.Top))
            {
                DatabaseService.Instance.SetSetting("WindowLeft", _window.Left.ToString("R", CultureInfo.InvariantCulture));
                DatabaseService.Instance.SetSetting("WindowTop", _window.Top.ToString("R", CultureInfo.InvariantCulture));
            }
        }

        private void ExitApp()
        {
            SaveState();
            _window?.PrepareForExit();
            Application.Current.Shutdown();
        }

        private void ShowRippleFromParameter(object unused)
        {
            // 按钮点击的波纹由 MainWindow / PlayerBar 代码后台处理。
        }

        private static int ToInt(object value)
        {
            if (value is int i) return i;
            return int.TryParse(value?.ToString(), out int result) ? result : 0;
        }

        private static int ParseInt(string text, int min, int max)
        {
            int value = int.TryParse(text, out int parsed) ? parsed : min;
            return Math.Max(min, Math.Min(max, value));
        }

        private static double ParseDouble(string text, double fallback)
        {
            return double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out double value) ? value : fallback;
        }

        private static string NormalizeMode(string mode)
        {
            return mode == "single" || mode == "shuffle" ? mode : "list";
        }

        private void Raise(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
