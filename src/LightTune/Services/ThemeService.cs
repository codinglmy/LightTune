using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace LightTune.Services
{
    public sealed class ThemeService
    {
        private static readonly ThemeService _instance = new ThemeService();

        // 画刷放在独立的资源字典里，由 Attach 挂到窗口 Resources；DynamicResource 优先于应用级资源。
        // 注意：窗口加载后资源字典会被封存，里面的画刷不能 BeginAnimation，因此过渡用逐帧替换画刷实现。
        private readonly Dictionary<string, SolidColorBrush> _brushes = new Dictionary<string, SolidColorBrush>();
        private readonly Dictionary<string, Color> _current = new Dictionary<string, Color>();
        private readonly Dictionary<string, Color> _light = new Dictionary<string, Color>();
        private readonly Dictionary<string, Color> _dark = new Dictionary<string, Color>();

        private ResourceDictionary _resources;
        private Stopwatch _transitionWatch;
        private Dictionary<string, Color> _transitionPalette;
        private Dictionary<string, Color> _transitionStart;
        private bool _renderingHooked;

        public static ThemeService Instance => _instance;

        public bool IsDark { get; private set; }

        public event Action ThemeChanged;

        private ThemeService()
        {
            // 暗色主题在原稿基础上整体提亮一档，改为偏中性的石墨灰，减轻纯黑压抑感。
            // 浅色主题由纯白改为柔和的暖灰白，降低整体亮度但不改变主色识别度。
            Add("AppBackgroundBrush", Hex("#F7F7F8"), Hex("#303135"));
            Add("OuterBackgroundBrush", Hex("#E8EAED"), Hex("#26272B"));
            Add("SurfaceBrush", Hex("#F1F2F4"), Hex("#3B3C40"));
            Add("BorderBrush", Hex("#D9DBDE"), Hex("#4A4B50"));
            Add("BorderStrongBrush", Hex("#B9BCC1"), Hex("#66676C"));
            Add("TextBrush", Hex("#292A2D"), Hex("#F3F3F5"));
            Add("Text2Brush", Hex("#676A70"), Hex("#D0D0D5"));
            Add("Text3Brush", Hex("#9BA0A6"), Hex("#A6A6AD"));
            Add("AccentBrush", Hex("#3F51B5"), Hex("#7986CB"));
            Add("AccentDeepBrush", Hex("#303F9F"), Hex("#3F51B5"));
            Add("AccentSoftBrush", Hex("#E8EAF6"), Hex("#414967"));
            Add("SelectedRowBrush", Hex("#EEF1F8"), Hex("#3E4460"));
            Add("SpecDimBrush", Hex("#D5D9D7"), Hex("#4A544F"));
            Add("SpecOnBrush", Hex("#8FB9A6"), Hex("#8FB9A6"));
            Add("CurrentTextBrush", Hex("#303F9F"), Hex("#E0E4FF"));
            Add("CurrentMetaBrush", Hex("#3F51B5"), Hex("#B9C4FF"));
            Add("ToastBackgroundBrush", Hex("#323232"), Hex("#323232"));
            Add("VinylLabelBrush", Hex("#C62828"), Hex("#C62828"));
            Add("RippleBorderBrush", Color.FromArgb(140, 63, 81, 181), Color.FromArgb(180, 121, 134, 203));
            Add("RippleFillBrush", Color.FromArgb(30, 63, 81, 181), Color.FromArgb(38, 121, 134, 203));
        }

        private static Color Hex(string value)
        {
            return (Color)ColorConverter.ConvertFromString(value);
        }

        private void Add(string key, Color light, Color dark)
        {
            _light[key] = light;
            _dark[key] = dark;
        }

        public void Initialize()
        {
            _resources = new ResourceDictionary();
            foreach (var pair in _light)
            {
                _current[pair.Key] = pair.Value;
                var brush = new SolidColorBrush(pair.Value);
                _brushes[pair.Key] = brush;
                SetResource(pair.Key, brush);
            }

            IsDark = DatabaseService.Instance.GetSetting("Theme", "light") == "dark";
            Apply(IsDark, false);
        }

        /// <summary>把主题画刷挂到窗口资源上：窗口范围的 DynamicResource 优先于 Application.Resources。</summary>
        public void Attach(FrameworkElement element)
        {
            if (element == null || _resources == null) return;
            // MainWindow 自身没有 Window.Resources，直接替换不会丢失已有资源。
            element.Resources = _resources;
        }

        private void SetResource(string key, SolidColorBrush brush)
        {
            if (_resources == null) return;
            _resources[key] = brush;
        }

        public SolidColorBrush Brush(string key)
        {
            return _brushes.TryGetValue(key, out var brush) ? brush : Brushes.Transparent;
        }

        public void SetTheme(bool dark)
        {
            if (IsDark == dark) return;
            IsDark = dark;
            Apply(dark, true);
        }

        private void Apply(bool dark, bool animate)
        {
            var palette = dark ? _dark : _light;

            if (!animate)
            {
                StopTransition();
                foreach (var pair in palette)
                {
                    _current[pair.Key] = pair.Value;
                    var brush = new SolidColorBrush(pair.Value);
                    _brushes[pair.Key] = brush;
                    SetResource(pair.Key, brush);
                }
                return;
            }

            StartTransition(palette);
        }

        private void StartTransition(Dictionary<string, Color> palette)
        {
            StopTransition();
            _transitionStart = new Dictionary<string, Color>(_current);
            _transitionPalette = palette;
            // 用渲染帧同步的 240ms 线性插值，而不是 DispatcherTimer；定时器优先级低且帧不同步会卡顿。
            _transitionWatch = Stopwatch.StartNew();
            if (!_renderingHooked)
            {
                _renderingHooked = true;
                CompositionTarget.Rendering += OnRendering;
            }
        }

        private void OnRendering(object sender, EventArgs e)
        {
            var watch = _transitionWatch;
            var palette = _transitionPalette;
            if (watch == null || palette == null) return;

            double t = watch.Elapsed.TotalMilliseconds / 240d;
            bool finished = t >= 1d;
            if (finished) t = 1d;

            foreach (var pair in palette)
            {
                Color from = _transitionStart != null && _transitionStart.TryGetValue(pair.Key, out var c)
                    ? c : pair.Value;
                Color color = Interpolate(from, pair.Value, t);
                _current[pair.Key] = color;
                // 资源字典被封存后画刷会冻结，不能改 Color；每帧换新画刷让 DynamicResource 取到新颜色。
                var brush = new SolidColorBrush(color);
                _brushes[pair.Key] = brush;
                SetResource(pair.Key, brush);
            }

            if (finished)
            {
                StopTransition();
                ThemeChanged?.Invoke();
            }
        }

        private void StopTransition()
        {
            if (_renderingHooked)
            {
                CompositionTarget.Rendering -= OnRendering;
                _renderingHooked = false;
            }
            if (_transitionWatch != null)
            {
                _transitionWatch.Stop();
                _transitionWatch = null;
            }
            _transitionPalette = null;
            _transitionStart = null;
        }

        private static Color Interpolate(Color from, Color to, double t)
        {
            return Color.FromArgb(
                Blend(from.A, to.A, t),
                Blend(from.R, to.R, t),
                Blend(from.G, to.G, t),
                Blend(from.B, to.B, t));
        }

        private static byte Blend(byte from, byte to, double t)
        {
            double value = from + (to - from) * t;
            if (value < 0) value = 0;
            if (value > 255) value = 255;
            return (byte)Math.Round(value);
        }
    }
}
