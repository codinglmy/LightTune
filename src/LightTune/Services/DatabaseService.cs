using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;

namespace LightTune.Services
{
    public sealed class TrackRecord
    {
        public int Id { get; set; }
        public string FilePath { get; set; }
        public string Title { get; set; }
        public double DurationSeconds { get; set; }
        public int PlayCount { get; set; }
    }

    public sealed class PlaylistRecord
    {
        public int Id { get; set; }
        public string Key { get; set; }
        public string NameZh { get; set; }
        public string NameEn { get; set; }
        public int ItemCount { get; set; }
    }

    public sealed class DatabaseService
    {
        private static readonly DatabaseService _instance = new DatabaseService();
        private readonly object _sync = new object();
        private SQLiteConnection _connection;

        public static DatabaseService Instance => _instance;

        public string DatabasePath { get; private set; }

        // 歌单模型版本：v1 是 20 个内置假歌单，v2 起只有用户歌单。
        private const string PlaylistSchemaVersion = "2";

        private DatabaseService()
        {
        }

        public void Initialize()
        {
            lock (_sync)
            {
                if (_connection != null) return;

                DatabasePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LightTune.db");
                _connection = new SQLiteConnection("Data Source=" + DatabasePath + ";Version=3;");
                _connection.Open();

                Execute(@"
CREATE TABLE IF NOT EXISTS Settings (
    Key TEXT PRIMARY KEY,
    Value TEXT NOT NULL
);");
                Execute(@"
CREATE TABLE IF NOT EXISTS Tracks (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    FilePath TEXT NOT NULL UNIQUE,
    Title TEXT NOT NULL,
    DurationSeconds REAL NOT NULL DEFAULT 0,
    PlayCount INTEGER NOT NULL DEFAULT 0,
    LastPositionSeconds REAL NOT NULL DEFAULT 0,
    LastPlayedAt TEXT
);");
                Execute(@"
CREATE TABLE IF NOT EXISTS Playlists (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Key TEXT NOT NULL UNIQUE,
    NameZh TEXT NOT NULL,
    NameEn TEXT NOT NULL,
    ItemCount INTEGER NOT NULL DEFAULT 0,
    SortOrder INTEGER NOT NULL DEFAULT 0
);");
                Execute(@"
CREATE TABLE IF NOT EXISTS PlaylistTracks (
    PlaylistId INTEGER NOT NULL,
    TrackId INTEGER NOT NULL,
    PRIMARY KEY (PlaylistId, TrackId)
);");
                // 「清单里移除」的路径记在这里，避免启动时扫描 music 目录又把文件加回来。
                Execute(@"
CREATE TABLE IF NOT EXISTS RemovedPaths (
    FilePath TEXT PRIMARY KEY
);");

                SeedPlaylists();
            }
        }

        /// <summary>
        /// v2 起不再预置 20 个假歌单：首次进入只建一个可删可清空的「默认曲库」。
        /// 版本号只写一次，因此用户之后即使删掉默认曲库，重启也不会被强行加回来。
        /// </summary>
        private void SeedPlaylists()
        {
            if (GetSetting("PlaylistSchema", string.Empty) == PlaylistSchemaVersion) return;

            // 整个迁移放在一个事务里：中途失败不会留下「歌单已清空、关联表残留」的中间态。
            // 版本号必须最后写——若先写版本号再建默认曲库，进程在两者之间退出会导致默认曲库永远不被补建。
            using (var tx = _connection.BeginTransaction())
            {
                ExecuteTx(tx, "DELETE FROM PlaylistTracks;");
                ExecuteTx(tx, "DELETE FROM Playlists;");
                ExecuteTx(tx, @"INSERT INTO Playlists (Key, NameZh, NameEn, ItemCount, SortOrder)
                                 VALUES ('default', '默认曲库', 'Default library', 0, 0);");
                // 旧歌单整体重建后，曲库种子标记必须失效，否则默认曲库会永远空着。
                ExecuteTx(tx, "DELETE FROM Settings WHERE Key = 'DefaultSeeded';");
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "INSERT OR REPLACE INTO Settings (Key, Value) VALUES ('PlaylistSchema', @v);";
                    cmd.Parameters.AddWithValue("@v", PlaylistSchemaVersion);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        private void ExecuteTx(SQLiteTransaction tx, string sql)
        {
            using (var cmd = _connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }
        }

        private void Execute(string sql)
        {
            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }
        }

        public string GetSetting(string key, string defaultValue)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT Value FROM Settings WHERE Key = @key;";
                    cmd.Parameters.AddWithValue("@key", key);
                    object result = cmd.ExecuteScalar();
                    return result == null || result == DBNull.Value ? defaultValue : result.ToString();
                }
            }
        }

        public void SetSetting(string key, string value)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = @"INSERT OR REPLACE INTO Settings (Key, Value) VALUES (@key, @value);";
                    cmd.Parameters.AddWithValue("@key", key);
                    cmd.Parameters.AddWithValue("@value", value ?? string.Empty);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public List<TrackRecord> LoadTracks()
        {
            lock (_sync)
            {
                var list = new List<TrackRecord>();
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = @"SELECT Id, FilePath, Title, DurationSeconds, PlayCount FROM Tracks ORDER BY Title COLLATE NOCASE;";
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new TrackRecord
                            {
                                Id = reader.GetInt32(0),
                                FilePath = reader.GetString(1),
                                Title = reader.GetString(2),
                                DurationSeconds = reader.GetDouble(3),
                                PlayCount = reader.GetInt32(4)
                            });
                        }
                    }
                }
                return list;
            }
        }

        public int UpsertTrack(string filePath, string title, double durationSeconds)
        {
            lock (_sync)
            {
                using (var find = _connection.CreateCommand())
                {
                    find.CommandText = "SELECT Id FROM Tracks WHERE FilePath = @path;";
                    find.Parameters.AddWithValue("@path", filePath);
                    object existing = find.ExecuteScalar();
                    if (existing != null && existing != DBNull.Value)
                    {
                        int id = Convert.ToInt32(existing);
                        using (var update = _connection.CreateCommand())
                        {
                            update.CommandText = @"UPDATE Tracks SET Title = @title, DurationSeconds = CASE WHEN @duration > 0 THEN @duration ELSE DurationSeconds END WHERE Id = @id;";
                            update.Parameters.AddWithValue("@title", title);
                            update.Parameters.AddWithValue("@duration", durationSeconds);
                            update.Parameters.AddWithValue("@id", id);
                            update.ExecuteNonQuery();
                        }
                        return id;
                    }
                }

                using (var insert = _connection.CreateCommand())
                {
                    insert.CommandText = @"INSERT INTO Tracks (FilePath, Title, DurationSeconds) VALUES (@path, @title, @duration);
                                           SELECT last_insert_rowid();";
                    insert.Parameters.AddWithValue("@path", filePath);
                    insert.Parameters.AddWithValue("@title", title);
                    insert.Parameters.AddWithValue("@duration", durationSeconds);
                    return Convert.ToInt32(insert.ExecuteScalar());
                }
            }
        }

        public List<PlaylistRecord> LoadPlaylists()
        {
            lock (_sync)
            {
                var list = new List<PlaylistRecord>();
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = @"SELECT Id, Key, NameZh, NameEn, ItemCount FROM Playlists ORDER BY SortOrder;";
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new PlaylistRecord
                            {
                                Id = reader.GetInt32(0),
                                Key = reader.GetString(1),
                                NameZh = reader.GetString(2),
                                NameEn = reader.GetString(3),
                                ItemCount = reader.GetInt32(4)
                            });
                        }
                    }
                }
                return list;
            }
        }

        public void UpdateLocalPlaylistCount(int count)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "UPDATE Playlists SET ItemCount = @count WHERE Key = 'local';";
                    cmd.Parameters.AddWithValue("@count", count);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>歌单里由用户拖入的歌曲数量（种子数量与用户添加量分开保存，避免重复计数）。</summary>
        public int GetPlaylistTrackCount(int playlistId)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*) FROM PlaylistTracks WHERE PlaylistId = @id;";
                    cmd.Parameters.AddWithValue("@id", playlistId);
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        /// <summary>读取歌单实际包含的曲目 Id，用于切换歌单时刷新列表。</summary>
        public HashSet<int> GetPlaylistTrackIds(int playlistId)
        {
            var ids = new HashSet<int>();
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT TrackId FROM PlaylistTracks WHERE PlaylistId = @id;";
                    cmd.Parameters.AddWithValue("@id", playlistId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read()) ids.Add(reader.GetInt32(0));
                    }
                }
            }
            return ids;
        }

        /// <summary>把歌曲加入歌单；已在歌单中时返回 false。</summary>
        public bool AddTrackToPlaylist(int playlistId, int trackId)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = @"INSERT OR IGNORE INTO PlaylistTracks (PlaylistId, TrackId) VALUES (@pid, @tid);";
                    cmd.Parameters.AddWithValue("@pid", playlistId);
                    cmd.Parameters.AddWithValue("@tid", trackId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        public bool RemoveTrackFromPlaylist(int playlistId, int trackId)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM PlaylistTracks WHERE PlaylistId = @pid AND TrackId = @tid;";
                    cmd.Parameters.AddWithValue("@pid", playlistId);
                    cmd.Parameters.AddWithValue("@tid", trackId);
                    return cmd.ExecuteNonQuery() > 0;
                }
            }
        }

        /// <summary>移动内置歌单曲目时同步递减种子计数（这类曲目不在关联表里）。</summary>
        public void DecrementPlaylistItemCount(int playlistId)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "UPDATE Playlists SET ItemCount = MAX(0, ItemCount - 1) WHERE Id = @id AND Key <> 'local';";
                    cmd.Parameters.AddWithValue("@id", playlistId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>新建用户歌单；NameZh/NameEn 都存用户输入的名称，语言切换时显示不变。</summary>
        public PlaylistRecord CreatePlaylist(string name)
        {
            lock (_sync)
            {
                int order;
                using (var seq = _connection.CreateCommand())
                {
                    seq.CommandText = "SELECT COALESCE(MAX(SortOrder), 0) + 1 FROM Playlists;";
                    order = Convert.ToInt32(seq.ExecuteScalar());
                }

                string key = "user_" + Guid.NewGuid().ToString("N");
                int id;
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = @"INSERT INTO Playlists (Key, NameZh, NameEn, ItemCount, SortOrder)
                                        VALUES (@key, @zh, @en, 0, @order);
                                        SELECT last_insert_rowid();";
                    cmd.Parameters.AddWithValue("@key", key);
                    cmd.Parameters.AddWithValue("@zh", name);
                    cmd.Parameters.AddWithValue("@en", name);
                    cmd.Parameters.AddWithValue("@order", order);
                    id = Convert.ToInt32(cmd.ExecuteScalar());
                }
                return new PlaylistRecord { Id = id, Key = key, NameZh = name, NameEn = name, ItemCount = 0 };
            }
        }

        /// <summary>清空歌单：去掉用户添加的曲目，并把内置种子计数归零。本地曲库不受影响。</summary>
        public void ClearPlaylist(int playlistId)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM PlaylistTracks WHERE PlaylistId = @id;";
                    cmd.Parameters.AddWithValue("@id", playlistId);
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "UPDATE Playlists SET ItemCount = 0 WHERE Id = @id AND Key <> 'local';";
                    cmd.Parameters.AddWithValue("@id", playlistId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>删除歌单及其关联；本地曲库不可删除。</summary>
        public void DeletePlaylist(int playlistId)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM PlaylistTracks WHERE PlaylistId = @id;";
                    cmd.Parameters.AddWithValue("@id", playlistId);
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM Playlists WHERE Id = @id AND Key <> 'local';";
                    cmd.Parameters.AddWithValue("@id", playlistId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>从曲库彻底移除曲目（不删除磁盘文件），并记入排除表。</summary>
        public void RemoveTrack(int trackId, string filePath)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM PlaylistTracks WHERE TrackId = @tid;";
                    cmd.Parameters.AddWithValue("@tid", trackId);
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM Tracks WHERE Id = @tid;";
                    cmd.Parameters.AddWithValue("@tid", trackId);
                    cmd.ExecuteNonQuery();
                }
                if (!string.IsNullOrEmpty(filePath))
                {
                    using (var cmd = _connection.CreateCommand())
                    {
                        cmd.CommandText = "INSERT OR IGNORE INTO RemovedPaths (FilePath) VALUES (@path);";
                        cmd.Parameters.AddWithValue("@path", filePath);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        public List<string> LoadRemovedPaths()
        {
            lock (_sync)
            {
                var list = new List<string>();
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "SELECT FilePath FROM RemovedPaths;";
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read()) list.Add(reader.GetString(0));
                    }
                }
                return list;
            }
        }

        public void MarkPathRemoved(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "INSERT OR IGNORE INTO RemovedPaths (FilePath) VALUES (@path);";
                    cmd.Parameters.AddWithValue("@path", path);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void UnmarkPathRemoved(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "DELETE FROM RemovedPaths WHERE FilePath = @path;";
                    cmd.Parameters.AddWithValue("@path", path);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void RecordPlayed(int trackId, double positionSeconds)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = @"UPDATE Tracks
                                        SET PlayCount = PlayCount + 1,
                                            LastPositionSeconds = @position,
                                            LastPlayedAt = @time
                                        WHERE Id = @id;";
                    cmd.Parameters.AddWithValue("@position", positionSeconds);
                    cmd.Parameters.AddWithValue("@time", DateTime.Now.ToString("s"));
                    cmd.Parameters.AddWithValue("@id", trackId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void UpdatePosition(int trackId, double positionSeconds)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "UPDATE Tracks SET LastPositionSeconds = @position WHERE Id = @id;";
                    cmd.Parameters.AddWithValue("@position", positionSeconds);
                    cmd.Parameters.AddWithValue("@id", trackId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void UpdateDuration(int trackId, double durationSeconds)
        {
            lock (_sync)
            {
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = "UPDATE Tracks SET DurationSeconds = @duration WHERE Id = @id;";
                    cmd.Parameters.AddWithValue("@duration", durationSeconds);
                    cmd.Parameters.AddWithValue("@id", trackId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                _connection?.Dispose();
                _connection = null;
            }
        }
    }
}
