using System;

namespace LightTune.Services
{
    /// <summary>
    /// 通过 Windows Shell 属性读取音频时长，无需额外解码库。
    /// Win7 及以上可用；失败时返回 0，界面显示 --:--。
    /// </summary>
    public static class DurationReader
    {
        public static double ReadSeconds(string filePath)
        {
            try
            {
                string folder = System.IO.Path.GetDirectoryName(filePath);
                string name = System.IO.Path.GetFileName(filePath);
                if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(name)) return 0;

                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null) return 0;

                dynamic shell = Activator.CreateInstance(shellType);
                dynamic directory = shell.Namespace(folder);
                if (directory == null) return 0;

                dynamic item = directory.ParseName(name);
                if (item == null) return 0;

                object raw = item.ExtendedProperty("System.Media.Duration");
                if (raw == null) return 0;

                string text = raw.ToString();
                // Shell 在多数系统返回 100ns ticks（整数）；部分版本直接返回浮点秒数。
                if (long.TryParse(text, out long ticks) && ticks > 0)
                    return ticks / 10000000.0;
                if (double.TryParse(text, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double seconds) && seconds > 0)
                    return seconds;
            }
            catch
            {
                return 0;
            }
            return 0;
        }
    }
}
