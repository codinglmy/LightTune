using System.Collections.Generic;
using System.ComponentModel;

namespace LightTune.Localization
{
    public sealed class Strings : INotifyPropertyChanged
    {
        private static readonly Strings _instance = new Strings();

        public static Strings Instance => _instance;

        public event PropertyChangedEventHandler PropertyChanged;

        public string Lang { get; private set; } = "zh";

        private static readonly Dictionary<string, string> Zh = new Dictionary<string, string>
        {
            { "appTitle", "轻听" },
            { "playlist", "歌单" },
            { "search", "搜索本地音乐" },
            { "clearSearch", "清除搜索" },
            { "colTitle", "标题" },
            { "colDuration", "时长" },
            { "settings", "设置" },
            { "settingsTitle", "设置" },
            { "setLang", "界面语言" },
            { "setLangSub", "Language" },
            { "setTheme", "深色主题" },
            { "setThemeSub", "切换明暗配色" },
            { "setAuto", "启动时自动播放" },
            { "setAutoSub", "打开软件后继续上次进度" },
            { "setBackground", "关闭应用后继续播放" },
            { "setBackgroundSub", "在后台保持音乐播放" },
            { "modeList", "列表循环" },
            { "modeSingle", "单曲循环" },
            { "modeShuffle", "随机播放" },
            { "prev", "上一曲" },
            { "play", "播放" },
            { "pause", "暂停" },
            { "next", "下一曲" },
            { "volume", "音量" },
            { "nowPlaying", "正在播放" },
            { "effectVinyl", "黑胶" },
            { "effectSpectrum", "频谱" },
            { "backToList", "返回歌单" },
            { "toPortrait", "切换为竖屏模式" },
            { "toLandscape", "切换为横屏模式" },
            { "minimize", "最小化" },
            { "maximize", "最大化" },
            { "restore", "还原" },
            { "close", "关闭" },
            { "tracksUnit", "首" },
            { "foldersUnit", "个文件夹" },
            { "noPlaylist", "暂无歌单" },
            { "createPlaylistFirst", "请先新建一个歌单" },
            { "trayOpen", "打开轻听" },
            { "trayPlayPause", "播放 / 暂停" },
            { "trayExit", "退出" },
            { "dropAdded", "已添加 {0} 首歌曲" },
            { "dropNoAudio", "未发现可添加的音频文件" },
            { "playlistAdded", "已添加到「{0}」" },
            { "playlistMoved", "已移动至「{0}」" },
            { "playlistExists", "歌曲已在「{0}」中" },
            { "ctxNewPlaylist", "新建歌单" },
            { "ctxAddSongs", "添加歌曲" },
            { "ctxAddFolder", "添加目录" },
            { "ctxClearPlaylist", "清空歌单" },
            { "ctxDeletePlaylist", "删除歌单" },
            { "ctxAddToOther", "添加至其他歌单" },
            { "ctxMoveToOther", "移动至其他歌单" },
            { "ctxRemoveFromList", "清单里移除" },
            { "newPlaylistTitle", "新建歌单" },
            { "newPlaylistHint", "输入歌单名称" },
            { "dialogOk", "确定" },
            { "dialogCancel", "取消" },
            { "playlistNameEmpty", "请输入歌单名称" },
            { "playlistCreated", "已创建歌单「{0}」" },
            { "playlistCleared", "已清空「{0}」" },
            { "playlistDeleted", "已删除「{0}」" },
            { "trackRemoved", "已从清单移除" },
            { "mediaErrorPrefix", "播放失败：" },
            { "mediaEngineMissing", "播放内核加载失败，请确认发布包中的 libvlc 目录完整。" },
            { "songsAddedToPlaylist", "已添加 {0} 首歌曲到「{1}」" },
            { "addSongsTitle", "选择歌曲文件" },
            { "addFolderTitle", "选择包含歌曲的文件夹" },
            { "noOtherPlaylist", "暂无其他歌单" },
            { "pl_local", "本地曲库" },
            { "pl_fav", "我喜欢的" },
            { "pl_recent", "最近播放" },
            { "pl_night", "深夜通勤" },
            { "pl_weekend", "周末清单" },
            { "pl_drive", "开车必听" },
            { "pl_rain", "雨天氛围" },
            { "pl_coffee", "咖啡馆" },
            { "pl_classic", "经典重现" },
            { "pl_oldies", "老歌收藏" },
            { "pl_jazz", "爵士小调" },
            { "pl_lounge", "轻音乐" },
            { "pl_workout", "健身节拍" },
            { "pl_reading", "阅读背景" },
            { "pl_sleep", "睡前故事" },
            { "pl_roadtrip", "公路旅行" },
            { "pl_party", "派对热歌" },
            { "pl_chill", "放松时刻" },
            { "pl_y2k", "千禧回忆" },
            { "pl_covers", "翻唱合集" }
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "appTitle", "LightTune" },
            { "playlist", "Playlists" },
            { "search", "Search local music" },
            { "clearSearch", "Clear search" },
            { "colTitle", "Title" },
            { "colDuration", "Duration" },
            { "settings", "Settings" },
            { "settingsTitle", "Settings" },
            { "setLang", "Interface language" },
            { "setLangSub", "Language" },
            { "setTheme", "Dark theme" },
            { "setThemeSub", "Switch between light and dark" },
            { "setAuto", "Auto play on startup" },
            { "setAutoSub", "Resume last position at launch" },
            { "setBackground", "Keep playing after closing" },
            { "setBackgroundSub", "Continue playback in background" },
            { "modeList", "Repeat all" },
            { "modeSingle", "Repeat one" },
            { "modeShuffle", "Shuffle" },
            { "prev", "Previous" },
            { "play", "Play" },
            { "pause", "Pause" },
            { "next", "Next" },
            { "volume", "Volume" },
            { "nowPlaying", "Now playing" },
            { "effectVinyl", "Vinyl" },
            { "effectSpectrum", "Spectrum" },
            { "backToList", "Back to library" },
            { "toPortrait", "Switch to portrait" },
            { "toLandscape", "Switch to landscape" },
            { "minimize", "Minimize" },
            { "maximize", "Maximize" },
            { "restore", "Restore" },
            { "close", "Close" },
            { "tracksUnit", "tracks" },
            { "foldersUnit", "folders" },
            { "noPlaylist", "No playlists" },
            { "createPlaylistFirst", "Please create a playlist first" },
            { "trayOpen", "Open LightTune" },
            { "trayPlayPause", "Play / Pause" },
            { "trayExit", "Exit" },
            { "dropAdded", "Added {0} tracks" },
            { "dropNoAudio", "No supported audio files found" },
            { "playlistAdded", "Added to {0}" },
            { "playlistMoved", "Moved to {0}" },
            { "playlistExists", "Already in {0}" },
            { "ctxNewPlaylist", "New playlist" },
            { "ctxAddSongs", "Add songs" },
            { "ctxAddFolder", "Add folder" },
            { "ctxClearPlaylist", "Clear playlist" },
            { "ctxDeletePlaylist", "Delete playlist" },
            { "ctxAddToOther", "Add to another playlist" },
            { "ctxMoveToOther", "Move to another playlist" },
            { "ctxRemoveFromList", "Remove from list" },
            { "newPlaylistTitle", "New playlist" },
            { "newPlaylistHint", "Playlist name" },
            { "dialogOk", "OK" },
            { "dialogCancel", "Cancel" },
            { "playlistNameEmpty", "Please enter a playlist name" },
            { "playlistCreated", "Created playlist {0}" },
            { "playlistCleared", "Cleared {0}" },
            { "playlistDeleted", "Deleted {0}" },
            { "trackRemoved", "Removed from list" },
            { "mediaErrorPrefix", "Playback error: " },
            { "mediaEngineMissing", "Playback engine failed to load. Ensure the libvlc folder is complete." },
            { "songsAddedToPlaylist", "Added {0} tracks to {1}" },
            { "addSongsTitle", "Select audio files" },
            { "addFolderTitle", "Select a folder containing audio files" },
            { "noOtherPlaylist", "No other playlists" },
            { "pl_local", "Local library" },
            { "pl_fav", "Liked songs" },
            { "pl_recent", "Recently played" },
            { "pl_night", "Night commute" },
            { "pl_weekend", "Weekend mix" },
            { "pl_drive", "Driving" },
            { "pl_rain", "Rainy day" },
            { "pl_coffee", "Coffee house" },
            { "pl_classic", "Classics" },
            { "pl_oldies", "Oldies" },
            { "pl_jazz", "Jazz" },
            { "pl_lounge", "Lounge" },
            { "pl_workout", "Workout" },
            { "pl_reading", "Reading" },
            { "pl_sleep", "Sleep" },
            { "pl_roadtrip", "Road trip" },
            { "pl_party", "Party" },
            { "pl_chill", "Chill" },
            { "pl_y2k", "Y2K hits" },
            { "pl_covers", "Covers" }
        };

        private Strings()
        {
        }

        public void SetLanguage(string lang)
        {
            Lang = lang == "en" ? "en" : "zh";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        }

        public string T(string key)
        {
            var dict = Lang == "en" ? En : Zh;
            return dict.TryGetValue(key, out string value) ? value : key;
        }

        public string AppTitle => T("appTitle");
        public string PlaylistHeader => T("playlist");
        public string SearchHint => T("search");
        public string ClearSearch => T("clearSearch");
        public string ColTitle => T("colTitle");
        public string ColDuration => T("colDuration");
        public string SettingsTitle => T("settings");
        public string InterfaceLanguage => T("setLang");
        public string LanguageSubtitle => T("setLangSub");
        public string DarkTheme => T("setTheme");
        public string ThemeSubtitle => T("setThemeSub");
        public string AutoPlay => T("setAuto");
        public string AutoPlaySubtitle => T("setAutoSub");
        public string BackgroundPlay => T("setBackground");
        public string BackgroundPlaySubtitle => T("setBackgroundSub");
        public string ModeList => T("modeList");
        public string ModeSingle => T("modeSingle");
        public string ModeShuffle => T("modeShuffle");
        public string Previous => T("prev");
        public string Play => T("play");
        public string Pause => T("pause");
        public string Next => T("next");
        public string Volume => T("volume");
        public string NowPlaying => T("nowPlaying");
        public string Vinyl => T("effectVinyl");
        public string Spectrum => T("effectSpectrum");
        public string BackToList => T("backToList");
        public string ToPortrait => T("toPortrait");
        public string ToLandscape => T("toLandscape");
        public string Minimize => T("minimize");
        public string Maximize => T("maximize");
        public string Restore => T("restore");
        public string Close => T("close");
        public string TracksUnit => T("tracksUnit");
        public string FoldersUnit => T("foldersUnit");
        public string NoPlaylist => T("noPlaylist");
        public string CreatePlaylistFirst => T("createPlaylistFirst");
        public string TrayOpen => T("trayOpen");
        public string TrayPlayPause => T("trayPlayPause");
        public string TrayExit => T("trayExit");
        public string DropAddedFormat => T("dropAdded");
        public string DropNoAudio => T("dropNoAudio");
        public string PlaylistAddedFormat => T("playlistAdded");
        public string PlaylistMovedFormat => T("playlistMoved");
        public string PlaylistExistsFormat => T("playlistExists");
        public string CtxNewPlaylist => T("ctxNewPlaylist");
        public string CtxAddSongs => T("ctxAddSongs");
        public string CtxAddFolder => T("ctxAddFolder");
        public string CtxClearPlaylist => T("ctxClearPlaylist");
        public string CtxDeletePlaylist => T("ctxDeletePlaylist");
        public string CtxAddToOther => T("ctxAddToOther");
        public string CtxMoveToOther => T("ctxMoveToOther");
        public string CtxRemoveFromList => T("ctxRemoveFromList");
        public string NewPlaylistTitle => T("newPlaylistTitle");
        public string NewPlaylistHint => T("newPlaylistHint");
        public string DialogOk => T("dialogOk");
        public string DialogCancel => T("dialogCancel");
        public string PlaylistNameEmpty => T("playlistNameEmpty");
        public string PlaylistCreatedFormat => T("playlistCreated");
        public string PlaylistClearedFormat => T("playlistCleared");
        public string PlaylistDeletedFormat => T("playlistDeleted");
        public string TrackRemoved => T("trackRemoved");
        public string MediaErrorPrefix => T("mediaErrorPrefix");
        public string MediaEngineMissing => T("mediaEngineMissing");
        public string SongsAddedToPlaylistFormat => T("songsAddedToPlaylist");
        public string AddSongsTitle => T("addSongsTitle");
        public string AddFolderTitle => T("addFolderTitle");
        public string NoOtherPlaylist => T("noOtherPlaylist");
    }
}
