using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using LightTune.Services;
using LightTune.ViewModels;

namespace LightTune.Views
{
    public partial class DetailView : UserControl
    {
        private readonly int[] _levels = Enumerable.Repeat(4, 8).ToArray();
        private readonly List<Rectangle> _cells = new List<Rectangle>();
        private readonly List<SolidColorBrush> _brushes = new List<SolidColorBrush>();
        private readonly List<bool> _cellOn = new List<bool>();

        private const double TitleViewportWidth = 300;
        // 两份文字之间只留很小的自然间隔。间隔越接近视口宽度，空白段在视口内停留越久；
        // 40px 时前一份刚退场，后一份已经从右侧进入，视觉上连续不断。
        private const double TitleGap = 40;

        private DispatcherTimer _timer;
        private double _builtSize;
        private bool _loaded;
        private bool _subscribed;

        private MainViewModel Vm => DataContext as MainViewModel;

        public DetailView()
        {
            InitializeComponent();
            Loaded += DetailView_Loaded;
            DataContextChanged += DetailView_DataContextChanged;
            SizeChanged += DetailView_SizeChanged;
            IsVisibleChanged += DetailView_IsVisibleChanged;
        }

        private void DetailView_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!_loaded) return;
            SubscribeVm();
            Dispatcher.BeginInvoke(new Action(UpdateTitleMarquee), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void DetailView_Loaded(object sender, RoutedEventArgs e)
        {
            if (_loaded) return;
            _loaded = true;

            // 8 个 18px 方块 + 7 个 6px 间距 = 186px，正好等于舞台减去内边距后的尺寸。
            for (int i = 0; i < 15; i++)
            {
                var length = new GridLength(i % 2 == 0 ? 18 : 6);
                SpectrumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = length });
                SpectrumGrid.RowDefinitions.Add(new RowDefinition { Height = length });
            }

            for (int r = 0; r < 8; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    var brush = new SolidColorBrush(ThemeService.Instance.Brush("SpecDimBrush").Color);
                    var rect = new Rectangle
                    {
                        Fill = brush,
                        RadiusX = 3,
                        RadiusY = 3,
                        RenderTransform = new ScaleTransform(1, 1),
                        RenderTransformOrigin = new Point(0.5, 0.5)
                    };
                    Grid.SetRow(rect, r * 2);
                    Grid.SetColumn(rect, c * 2);
                    SpectrumGrid.Children.Add(rect);
                    _cells.Add(rect);
                    _brushes.Add(brush);
                    _cellOn.Add(false);
                }
            }
            Paint(false, true);

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += Timer_Tick;
            // 频谱 timer 只在详情页可见时运行，由 IsVisibleChanged 负责启停。

            SubscribeVm();
            ThemeService.Instance.ThemeChanged += ThemeService_ThemeChanged;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                BuildVinyl();
                UpdateSpin();
                UpdateTitleMarquee();
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void SubscribeVm()
        {
            var vm = Vm;
            if (vm == null || _subscribed) return;
            vm.PropertyChanged += Vm_PropertyChanged;
            _subscribed = true;
        }

        private void DetailView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!_loaded) return;
            // 横竖屏为瞬间切换，尺寸变化后直接按新舞台尺寸重建黑胶。
            Dispatcher.BeginInvoke(new Action(BuildVinyl), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>横竖屏尺寸落地后，按最终舞台尺寸重建黑胶。</summary>
        public void RefreshStage()
        {
            if (!_loaded) return;
            Dispatcher.BeginInvoke(new Action(BuildVinyl), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void Vm_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.IsPlaying) || e.PropertyName == nameof(MainViewModel.Effect))
                Dispatcher.BeginInvoke(new Action(UpdateSpin), System.Windows.Threading.DispatcherPriority.Loaded);
            else if (e.PropertyName == nameof(MainViewModel.CurrentTrack))
                Dispatcher.BeginInvoke(new Action(UpdateTitleMarquee), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void DetailView_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                // 仅在详情页可见时驱动频谱动画（Tick 内部再判断 effect/是否播放），切回曲库后停表避免空耗 CPU。
                _timer?.Start();
                Dispatcher.BeginInvoke(new Action(UpdateTitleMarquee), System.Windows.Threading.DispatcherPriority.Loaded);
            }
            else
            {
                _timer?.Stop();
                if (TitleMarquee.RenderTransform is TranslateTransform visibleTransform)
                    visibleTransform.BeginAnimation(TranslateTransform.XProperty, null);
            }
        }

        /// <summary>短标题居中显示；超出视口宽度时复制一份，以恒定速度从右往左无缝循环。</summary>
        private void UpdateTitleMarquee()
        {
            if (!_loaded) return;

            if (!(TitleMarquee.RenderTransform is TranslateTransform transform))
            {
                transform = new TranslateTransform();
                TitleMarquee.RenderTransform = transform;
            }
            transform.BeginAnimation(TranslateTransform.XProperty, null);
            transform.X = 0;

            // 标题文本完全由代码设置，两份内容始终一致，不依赖 Binding 的更新时机。
            string title = Vm?.CurrentTrack?.Title ?? string.Empty;
            TitleText.Text = title;
            TitleTextEcho.Text = title;
            if (string.IsNullOrEmpty(title))
            {
                TitleViewport.Width = 0;
                TitleMarquee.Width = 0;
                TitleTextEcho.Visibility = Visibility.Collapsed;
                return;
            }

            TitleText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double textWidth = TitleText.DesiredSize.Width;
            double textHeight = TitleText.DesiredSize.Height;
            Canvas.SetLeft(TitleText, 0);
            Canvas.SetTop(TitleText, 0);
            TitleMarquee.Height = textHeight;

            if (textWidth <= TitleViewportWidth)
            {
                TitleTextEcho.Visibility = Visibility.Collapsed;
                TitleViewport.Width = textWidth;
                TitleMarquee.Width = textWidth;
                return;
            }

            // 第二份紧接在第一份之后，只留 40px 自然间隔；循环位移与间隔用同一个 distance，
            // 保证第一份退场时第二份已从右侧进入，且回到起点时画面完全一致。
            double distance = textWidth + TitleGap;
            Canvas.SetLeft(TitleTextEcho, distance);
            Canvas.SetTop(TitleTextEcho, 0);
            TitleTextEcho.Visibility = Visibility.Visible;
            TitleViewport.Width = TitleViewportWidth;
            TitleMarquee.Width = distance + textWidth;

            // 约 16px/s，长标题缓慢滚动。
            double seconds = Math.Max(15, distance / 16.0);
            var animation = new DoubleAnimation(0, -distance, TimeSpan.FromSeconds(seconds))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            transform.BeginAnimation(TranslateTransform.XProperty, animation);
        }

        private void ThemeService_ThemeChanged()
        {
            Paint(false, true);
        }

        // 黑胶沟槽 + 高光：按舞台实际像素生成，横竖屏切换后自动重建。
        private void BuildVinyl()
        {
            double size = Stage.ActualWidth;
            if (size <= 40 || Math.Abs(size - _builtSize) < 0.5) return;
            _builtSize = size;

            Grooves.Children.Clear();
            Sheen.Children.Clear();

            double radius = size / 2;
            // CSS: repeating-radial-gradient(circle, rgba(255,255,255,.05) 0 1px, transparent 1px 4px)
            for (double r = radius - 3; r > 40; r -= 4)
            {
                var ring = new Ellipse
                {
                    Width = r * 2,
                    Height = r * 2,
                    Stroke = new SolidColorBrush(Color.FromArgb(13, 255, 255, 255)),
                    StrokeThickness = 1,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grooves.Children.Add(ring);
            }

            BuildSheen(radius);
        }

        // conic-gradient(from 210deg, transparent 0 25%, rgba(255,255,255,.07) 32%, transparent 42% 100%)
        // CSS 的 0deg 在正上方；换算到 WPF（0deg 在正右、顺时针）后亮带中心约 235°、半宽约 31°。
        // 用多片扇形切片做 alpha 衰减，模拟柔和光带，避免硬边三角。
        private void BuildSheen(double radius)
        {
            Sheen.Children.Clear();

            const double centerAngle = 235;
            const double halfWidth = 31;
            const int slices = 40;

            for (int i = 0; i < slices; i++)
            {
                double a0 = centerAngle - halfWidth + (2 * halfWidth) * i / slices;
                double a1 = centerAngle - halfWidth + (2 * halfWidth) * (i + 1) / slices;
                double t = Math.Abs((a0 + a1) / 2 - centerAngle) / halfWidth;
                int alpha = (int)Math.Round(18 * (1 - t) * (1 - t)); // .07 * 255 ≈ 18
                if (alpha < 1) continue;

                var wedge = new Path
                {
                    Data = SectorGeometry(radius, a0, a1),
                    Fill = new SolidColorBrush(Color.FromArgb((byte)alpha, 255, 255, 255)),
                    IsHitTestVisible = false
                };
                Sheen.Children.Add(wedge);
            }
        }

        private static Geometry SectorGeometry(double radius, double a0Deg, double a1Deg)
        {
            double a0 = a0Deg * Math.PI / 180;
            double a1 = a1Deg * Math.PI / 180;
            var center = new Point(radius, radius);
            var p0 = new Point(radius + radius * Math.Cos(a0), radius + radius * Math.Sin(a0));
            var p1 = new Point(radius + radius * Math.Cos(a1), radius + radius * Math.Sin(a1));

            var geometry = new StreamGeometry();
            using (StreamGeometryContext ctx = geometry.Open())
            {
                ctx.BeginFigure(center, true, true);
                ctx.LineTo(p0, true, false);
                ctx.ArcTo(p1, new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            }
            return geometry;
        }

        private void UpdateSpin()
        {
            var vm = Vm;
            bool playing = vm != null && vm.IsPlaying && vm.Effect == "vinyl";

            // 先读取动画当前值，再移除动画，否则 BeginAnimation(null) 会把角度打回基值 0。
            double from = VinylRotation.Angle;
            VinylRotation.BeginAnimation(RotateTransform.AngleProperty, null);

            if (!playing)
            {
                VinylRotation.Angle = from;
                return;
            }

            var animation = new DoubleAnimation(from, from + 360, TimeSpan.FromSeconds(5))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            VinylRotation.BeginAnimation(RotateTransform.AngleProperty, animation);
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            var vm = Vm;
            if (vm == null || !vm.IsPlaying || vm.Effect != "spectrum") return;

            var random = new Random(Guid.NewGuid().GetHashCode());
            for (int c = 0; c < 8; c++)
            {
                if (random.NextDouble() < 0.12) continue;
                int target = random.NextDouble() < 0.2 ? 1 : 2 + random.Next(7);
                _levels[c] += target > _levels[c] ? 1 : target < _levels[c] ? -1 : 0;
            }
            Paint(true, false);
        }

        private void Paint(bool animate, bool force)
        {
            Color onColor = ThemeService.Instance.Brush("SpecOnBrush").Color;
            Color offColor = ThemeService.Instance.Brush("SpecDimBrush").Color;

            for (int r = 0; r < 8; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    int index = r * 8 + c;
                    if (index >= _cells.Count) break;
                    bool on = (7 - r) < _levels[c];
                    if (!force && _cellOn[index] == on) continue;
                    _cellOn[index] = on;

                    var brush = _brushes[index];
                    Color target = on ? onColor : offColor;
                    if (animate)
                    {
                        brush.BeginAnimation(SolidColorBrush.ColorProperty,
                            new ColorAnimation(target, TimeSpan.FromMilliseconds(260)));
                        if (on && _cells[index].RenderTransform is ScaleTransform scale)
                        {
                            scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                                new DoubleAnimation(0.78, 1, TimeSpan.FromMilliseconds(220)));
                            scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                                new DoubleAnimation(0.78, 1, TimeSpan.FromMilliseconds(220)));
                        }
                    }
                    else
                    {
                        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                        brush.Color = target;
                    }
                }
            }
        }

        private void DetailRoot_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount < 2) return;
            var vm = Vm;
            if (vm == null) return;

            // 顶部返回/切换按钮、底部歌名区域不参与点击判定。
            var source = e.OriginalSource as DependencyObject;
            if (source != null && FindAncestor<ButtonBase>(source) != null) return;

            Point p = e.GetPosition(Stage);
            double w = Math.Max(1, Stage.ActualWidth);
            double h = Math.Max(1, Stage.ActualHeight);
            bool insideStage = p.X >= 0 && p.X <= w && p.Y >= 0 && p.Y <= h;
            // 舞台上下之外（歌名区、顶部留白）也不触发切歌。
            if (p.Y < -40 || p.Y > h + 40) return;

            RippleService.ShowAt(this, e);
            if (!insideStage)
            {
                if (p.X < 0) vm.PreviousCommand.Execute(null);
                else if (p.X > w) vm.NextCommand.Execute(null);
            }
            else
            {
                vm.PlayPauseCommand.Execute(null);
            }
            e.Handled = true;
        }

        private static T FindAncestor<T>(DependencyObject node) where T : DependencyObject
        {
            while (node != null)
            {
                if (node is T match) return match;
                node = VisualTreeHelper.GetParent(node);
            }
            return null;
        }
    }
}
