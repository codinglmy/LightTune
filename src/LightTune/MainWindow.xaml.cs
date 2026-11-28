using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LightTune.Services;
using LightTune.ViewModels;

namespace LightTune
{
    public partial class MainWindow : Window
    {
        private const int WmGetMinMaxInfo = 0x0024;
        private const int WmNcLButtonDblClk = 0x00A3;
        private const int WmNcHitTest = 0x0084;
        private const int HtCaption = 2;
        private const int HtClient = 1;
        // 窗口边缘 6 物理像素内不交给非客户区处理， Prevent 任何拖动缩放。
        private const int EdgeThickness = 6;
        private const uint MonitorDefaultToNearest = 0x00000002;
        // 与 App 中同名的注册消息：第二个实例启动时广播，主实例收到后显示界面。
        private static readonly int WmShowMainWindow = RegisterWindowMessage("LightTune_ShowMainWindow");

        private bool _detailBusy;
        private bool _closingHandled;

        public MainWindow()
        {
            InitializeComponent();
            Closing += MainWindow_Closing;
            SourceInitialized += MainWindow_SourceInitialized;
            PreviewMouseDown += Root_PreviewMouseDown;
        }

        private void MainWindow_Closing(object sender, CancelEventArgs e)
        {
            if (_closingHandled) return;
            var vm = DataContext as MainViewModel;
            if (vm != null && vm.KeepPlayingInBackground)
            {
                e.Cancel = true;
                Hide();
                TrayService.Instance.ShowIcon();
                return;
            }

            _closingHandled = true;
            vm?.SaveState();
            TrayService.Instance.HideIcon();
            Application.Current.Shutdown();
        }

        private void Root_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var vm = DataContext as MainViewModel;
            if (vm == null || !vm.IsSettingsOpen) return;
            if (IsDescendantOf(e.OriginalSource as DependencyObject, SettingsHost)) return;
            if (IsDescendantOf(e.OriginalSource as DependencyObject, SettingsButton)) return;
            vm.IsSettingsOpen = false;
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

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        public void PrepareForExit()
        {
            _closingHandled = true;
        }

        #region 最大化限制到工作区（避免无边框窗口盖住任务栏）

        private void MainWindow_SourceInitialized(object sender, EventArgs e)
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(WindowProc);
        }

        private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 已有实例收到第二实例的「显示界面」广播：把窗口唤回前台（隐藏在托盘时也有效）。
            if (WmShowMainWindow != 0 && msg == WmShowMainWindow)
            {
                TrayService.Instance.ShowWindow();
                handled = true;
                return IntPtr.Zero;
            }

            // 双击标题栏时 Windows 会发 WM_NCLBUTTONDBLCLK(HTCAPTION)，默认处理会最大化/还原。
            // 这里吞掉它，只保留右上角按钮作为切换入口；窗口拖动等其他非客户区消息不受影响。
            if (msg == WmNcLButtonDblClk && wParam.ToInt64() == HtCaption)
            {
                handled = true;
                return IntPtr.Zero;
            }

            // 禁止拖动窗口边缘改变大小：把落在边缘 6px 内的命中强制当作客户区。
            // WindowChrome 的 ResizeBorderThickness 已置 0，这里是双保险，防止系统仍上报缩放命中。
            if (msg == WmNcHitTest && IsOnWindowEdge(hwnd, lParam))
            {
                handled = true;
                return new IntPtr(HtClient);
            }

            // 只修正 lParam 中的最大化尺寸，不吞掉消息：WPF 与 WindowChrome 仍会处理
            // 同一条消息（例如写入 MinTrackSize / MaxTrackSize），并保留我们写回的值。
            if (msg == WmGetMinMaxInfo) ApplyWorkArea(hwnd, lParam);
            return IntPtr.Zero;
        }

        /// <summary>WM_NCHITTEST 的 lParam 是屏幕坐标；判断鼠标是否落在窗口外缘 6px 内。</summary>
        private static bool IsOnWindowEdge(IntPtr hwnd, IntPtr lParam)
        {
            long value = lParam.ToInt64();
            int x = unchecked((int)(short)(value & 0xFFFF));
            int y = unchecked((int)(short)((value >> 16) & 0xFFFF));

            if (!GetWindowRect(hwnd, out var rect)) return false;
            return x >= rect.Left && x < rect.Left + EdgeThickness ||
                   x < rect.Right && x >= rect.Right - EdgeThickness ||
                   y >= rect.Top && y < rect.Top + EdgeThickness ||
                   y < rect.Bottom && y >= rect.Bottom - EdgeThickness;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int RegisterWindowMessage(string lpString);

        private static void ApplyWorkArea(IntPtr hwnd, IntPtr lParam)
        {
            var mmi = (MinMaxInfo)Marshal.PtrToStructure(lParam, typeof(MinMaxInfo));
            IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            if (monitor != IntPtr.Zero)
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
                if (GetMonitorInfo(monitor, ref info))
                {
                    // ptMaxPosition 是相对显示器左上角的偏移，rcWork 已排除任务栏；
                    // 二者均为物理像素，与 WM_GETMINMAXINFO 一致，无需 DPI 换算。
                    mmi.MaxPosition.X = Math.Abs(info.Work.Left - info.Monitor.Left);
                    mmi.MaxPosition.Y = Math.Abs(info.Work.Top - info.Monitor.Top);
                    mmi.MaxSize.X = Math.Abs(info.Work.Right - info.Work.Left);
                    mmi.MaxSize.Y = Math.Abs(info.Work.Bottom - info.Work.Top);
                }
            }
            Marshal.StructureToPtr(mmi, lParam, false);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MonitorInfo
        {
            public int Size;
            public NativeRect Monitor;
            public NativeRect Work;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MinMaxInfo
        {
            public NativePoint Reserved;
            public NativePoint MaxSize;
            public NativePoint MaxPosition;
            public NativePoint MinTrackSize;
            public NativePoint MaxTrackSize;
        }

        #endregion

        /// <summary>
        /// 应用横竖屏尺寸：无过渡动画，瞬间切换。始终保持窗口右边缘固定：
        /// 横→竖宽度变小、左边缘右移，视觉上「从左往右缩小」；
        /// 竖→横宽度变大、左边缘左移，视觉上「从右往左扩大」。
        /// </summary>
        public void ApplyOrientation(bool portrait)
        {
            double targetWidth = portrait ? 420 : 920;
            double targetHeight = portrait ? 680 : 560;
            double minWidth = portrait ? 420 : 800;
            double minHeight = portrait ? 680 : 520;

            // 先放宽最小值再设定目标尺寸，否则横屏 MinWidth=800 会把竖屏 420 拉回 800。
            MinWidth = 0;
            MinHeight = 0;
            if (WindowState == WindowState.Maximized)
                WindowState = WindowState.Normal;

            // 记录当前右边缘。启动阶段 Left 尚未确定（NaN），此时交给窗口默认居中定位。
            bool positioned = IsLoaded && !double.IsNaN(Left) && !double.IsInfinity(Left);
            double right = positioned ? Left + Width : double.NaN;

            Width = targetWidth;
            Height = targetHeight;
            MinWidth = minWidth;
            MinHeight = minHeight;

            // 宽度变化后把左边缘挪回，使右边缘仍停在原处，形成收缩/扩展的方向感。
            if (positioned)
                Left = right - targetWidth;

            // 尺寸变化会触发 DetailView 的 SizeChanged 重建黑胶，这里再显式补一次更稳妥。
            Detail.RefreshStage();
        }

        public void ToggleDetail()
        {
            if (_detailBusy) return;
            if (Detail.Visibility == Visibility.Visible) HideDetail();
            else ShowDetail();
        }

        public void ShowDetail()
        {
            if (_detailBusy || Detail.Visibility == Visibility.Visible) return;
            _detailBusy = true;
            var vm = DataContext as MainViewModel;
            if (vm != null) vm.IsSettingsOpen = false;

            Detail.Visibility = Visibility.Visible;
            Detail.Opacity = 0;
            var transform = EnsureTransform();
            transform.Y = 14;

            var duration = TimeSpan.FromMilliseconds(250);
            var opacity = new DoubleAnimation(0, 1, duration);
            var offset = new DoubleAnimation(14, 0, duration);
            opacity.Completed += (s, e) =>
            {
                Library.Visibility = Visibility.Collapsed;
                _detailBusy = false;
            };
            Detail.BeginAnimation(UIElement.OpacityProperty, opacity);
            transform.BeginAnimation(TranslateTransform.YProperty, offset);
        }

        public void HideDetail()
        {
            if (_detailBusy || Detail.Visibility != Visibility.Visible) return;
            _detailBusy = true;

            var transform = EnsureTransform();
            var duration = TimeSpan.FromMilliseconds(250);
            var opacity = new DoubleAnimation(1, 0, duration);
            var offset = new DoubleAnimation(0, 14, duration);
            opacity.Completed += (s, e) =>
            {
                Detail.Visibility = Visibility.Collapsed;
                Detail.Opacity = 1;
                transform.Y = 0;
                Library.Visibility = Visibility.Visible;
                _detailBusy = false;
            };
            Detail.BeginAnimation(UIElement.OpacityProperty, opacity);
            transform.BeginAnimation(TranslateTransform.YProperty, offset);
        }

        private TranslateTransform EnsureTransform()
        {
            if (Detail.RenderTransform is TranslateTransform transform) return transform;
            transform = new TranslateTransform();
            Detail.RenderTransform = transform;
            return transform;
        }
    }
}
