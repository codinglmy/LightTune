using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LightTune.Services;
using LightTune.ViewModels;

namespace LightTune.Views
{
    public partial class PlayerBar : UserControl
    {
        private DispatcherTimer _hideTimer;
        private bool _seeking;
        private bool _hooksAttached;
        private bool _volumeClickOpened;

        private MainViewModel Vm => DataContext as MainViewModel;

        public PlayerBar()
        {
            InitializeComponent();
            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) };
            _hideTimer.Tick += (s, e) =>
            {
                _hideTimer.Stop();
                // 定时隐藏只用于滚轮调节；点击固定显示的场景由按钮再次点击关闭。
                VolumePopup.IsOpen = false;
            };
            Loaded += (s, e) => AttachWindowHooks();
        }

        private void AttachWindowHooks()
        {
            if (_hooksAttached) return;
            var window = Window.GetWindow(this);
            if (window == null) return;
            _hooksAttached = true;
            // StaysOpen=True 后由代码统一管理关闭：点击音量按钮以外的位置或窗口失焦时收起。
            window.PreviewMouseDown += Window_PreviewMouseDown;
            window.Deactivated += (s, e) => VolumePopup.IsOpen = false;
        }

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!VolumePopup.IsOpen) return;
            var source = e.OriginalSource as DependencyObject;
            if (source != null && IsDescendantOf(source, VolumeButton)) return;
            VolumePopup.IsOpen = false;
        }

        private void Prev_Click(object sender, RoutedEventArgs e)
        {
            RippleService.ShowAtMouse(this);
        }

        private void Next_Click(object sender, RoutedEventArgs e)
        {
            RippleService.ShowAtMouse(this);
        }

        private void VolumeButton_Click(object sender, RoutedEventArgs e)
        {
            AttachWindowHooks();
            _hideTimer.Stop();
            // 点击即切换：第一次展开，第二次立即收起，不再走延迟隐藏。
            _volumeClickOpened = !VolumePopup.IsOpen;
            VolumePopup.IsOpen = _volumeClickOpened;
        }

        private void VolumePopup_Closed(object sender, EventArgs e)
        {
            _hideTimer.Stop();
            _volumeClickOpened = false;
        }

        private void VolumePopup_Opened(object sender, EventArgs e)
        {
            // 横竖屏统一放在图标右侧：浮层 88×20 相对 28px 按钮垂直居中，右移 2px 留间距。
            VolumePopup.VerticalOffset = 4;
            VolumePopup.HorizontalOffset = 2;
        }

        private void Bar_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            Volume_MouseWheel(sender, e);
        }

        private void Volume_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            var vm = Vm;
            if (vm == null) return;

            double delta = e.Delta > 0 ? 5 : -5;
            vm.Volume = Math.Max(0, Math.Min(100, vm.Volume + delta));
            // 点击固定显示时不自动收起；仅滚轮触发的临时浮层才定时隐藏。
            if (!_volumeClickOpened)
            {
                VolumePopup.IsOpen = true;
                QueueHide(1300);
            }
            e.Handled = true;
        }

        private void QueueHide(int milliseconds)
        {
            _hideTimer.Stop();
            _hideTimer.Interval = TimeSpan.FromMilliseconds(milliseconds);
            _hideTimer.Start();
        }

        private void ProgressTrack_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var vm = Vm;
            if (e.LeftButton != MouseButtonState.Pressed || vm == null || vm.DurationSeconds <= 0) return;

            _seeking = true;
            vm.IsSeeking = true;
            ((FrameworkElement)sender).CaptureMouse();
            PreviewSeek(sender as FrameworkElement, e);
            e.Handled = true;
        }

        private void ProgressTrack_MouseMove(object sender, MouseEventArgs e)
        {
            if (_seeking) PreviewSeek(sender as FrameworkElement, e);
        }

        private void ProgressTrack_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_seeking) return;
            _seeking = false;
            var track = sender as FrameworkElement;
            track?.ReleaseMouseCapture();
            CommitSeek(track, e);
            // 只在按下并松开（含拖动结束）时出光圈，拖动过程中保持干净。
            RippleService.ShowAt(this, e);
            e.Handled = true;
        }

        private void ProgressTrack_LostCapture(object sender, MouseEventArgs e)
        {
            // 鼠标在窗口外松开等异常情况下，仍能结束拖动并应用跳转。
            if (!_seeking) return;
            _seeking = false;
            CommitSeek(sender as FrameworkElement, e);
        }

        private void PreviewSeek(FrameworkElement track, MouseEventArgs e)
        {
            var vm = Vm;
            if (vm == null) return;
            // 拖动过程中只更新显示，松手时才真正 Seek，避免频繁写数据库与重复解码定位。
            vm.ElapsedSeconds = SeekSeconds(track, e);
        }

        private void CommitSeek(FrameworkElement track, MouseEventArgs e)
        {
            var vm = Vm;
            if (vm == null) return;
            vm.IsSeeking = false;
            vm.Seek(SeekSeconds(track, e));
        }

        private int SeekSeconds(FrameworkElement track, MouseEventArgs e)
        {
            var vm = Vm;
            if (track == null || vm == null || vm.DurationSeconds <= 0) return 0;
            double width = track.ActualWidth;
            if (width <= 0) return 0;
            double x = e.GetPosition(track).X;
            double ratio = Math.Max(0, Math.Min(1, x / width));
            return (int)Math.Round(ratio * vm.DurationSeconds);
        }

        private void Bar_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount < 2) return;
            var source = e.OriginalSource as DependencyObject;
            // 仅模式切换图标左侧、音量图标右侧的空白热区可双击进出详情页；
            // 中间图标区、进度条、时间文字等一律不响应。
            if (!IsDescendantOf(source, LeftDetailZone) && !IsDescendantOf(source, RightDetailZone)) return;

            RippleService.ShowAt(this, e);
            var window = Window.GetWindow(this) as MainWindow;
            window?.ToggleDetail();
            e.Handled = true;
        }

        private static bool IsDescendantOf(DependencyObject node, DependencyObject ancestor)
        {
            while (node != null)
            {
                if (ReferenceEquals(node, ancestor)) return true;
                node = VisualTreeHelper.GetParent(node) as DependencyObject ?? LogicalTreeHelper.GetParent(node);
            }
            return false;
        }
    }
}
