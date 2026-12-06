using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LightTune.Models;

namespace LightTune.Services
{
    public static class LibraryScanner
    {
        private static readonly string[] Extensions = { ".mp3", ".wav", ".aac", ".m4a", ".flac", ".ape" };

        public static bool IsAudioFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return Extensions.Contains(Path.GetExtension(path).ToLowerInvariant());
        }

        /// <summary>把拖入的文件/目录展开为音频文件列表；目录递归扫描。</summary>
        public static List<string> ExpandFiles(IEnumerable<string> paths)
        {
            var result = new List<string>();
            if (paths == null) return result;

            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path)) continue;
                if (Directory.Exists(path))
                {
                    string[] found;
                    try
                    {
                        // 必须在这里完成枚举：EnumerateFiles 是惰性的，权限异常会在 try 外抛出。
                        found = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
                    }
                    catch
                    {
                        continue;
                    }
                    result.AddRange(found.Where(IsAudioFile));
                }
                else if (File.Exists(path) && IsAudioFile(path))
                {
                    result.Add(path);
                }
            }
            return result;
        }

        public static string ResolveMusicFolder(DatabaseService db)
        {
            string saved = db.GetSetting("MusicFolder", string.Empty);
            if (!string.IsNullOrEmpty(saved) && Directory.Exists(saved)) return saved;

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidates = new[]
            {
                Path.Combine(baseDir, "music"),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "music")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "music")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "..", "music")),
                Path.GetFullPath(Path.Combine(baseDir, "..", "music"))
            };

            foreach (string candidate in candidates)
            {
                if (!Directory.Exists(candidate)) continue;
                db.SetSetting("MusicFolder", candidate);
                return candidate;
            }

            string created = Path.Combine(baseDir, "music");
            Directory.CreateDirectory(created);
            db.SetSetting("MusicFolder", created);
            return created;
        }

        public static List<TrackItem> Scan(string folder, DatabaseService db)
        {
            var result = new List<TrackItem>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return result;

            // 用户在「清单里移除」的文件仍留在磁盘上，扫描时按排除表跳过，重启后不再出现。
            var removed = new HashSet<string>(db.LoadRemovedPaths(), StringComparer.OrdinalIgnoreCase);
            string[] allFiles;
            try
            {
                allFiles = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            }
            catch
            {
                // music 目录下存在无权访问的子目录时，跳过扫描而不是让启动崩溃。
                return result;
            }
            var files = allFiles
                .Where(IsAudioFile)
                .Where(f => !removed.Contains(f))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var existing = db.LoadTracks();
            int index = 1;
            foreach (string file in files)
            {
                string title = Path.GetFileNameWithoutExtension(file);
                TrackRecord record = existing.FirstOrDefault(t =>
                    string.Equals(t.FilePath, file, StringComparison.OrdinalIgnoreCase));
                double duration = record?.DurationSeconds ?? 0;
                if (duration <= 0) duration = DurationReader.ReadSeconds(file);

                int id = db.UpsertTrack(file, title, duration);
                result.Add(new TrackItem
                {
                    Id = id,
                    Index = index++,
                    FilePath = file,
                    Title = title,
                    DurationSeconds = duration
                });
            }
            return result;
        }
    }
}
