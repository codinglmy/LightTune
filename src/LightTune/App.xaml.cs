using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using LightTune.Localization;
using LightTune.Services;
using LightTune.ViewModels;

namespace LightTune
{
    public partial class App : Application
    {
        private MainViewModel _viewModel;
        private static Mutex _singleInstanceMutex;
        private bool _isPrimaryInstance;
        private const string SingleInstanceMutexName = @"Local\LightTune_SingleInstance_Mutex";
        private const string ShowWindowMessageName = "LightTune_ShowMainWindow";

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            // 单实例检测：命名 Mutex 在同一用户会话内唯一。若已有实例持有，
            // 广播一条自定义消息让它把界面显示出来，然后立即退出当前实例。
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            _isPrimaryInstance = createdNew;
            if (!createdNew)
            {
                int msg = RegisterWindowMessage(ShowWindowMessageName);
                if (msg != 0)
                    PostMessage(new IntPtr(0xFFFF), msg, IntPtr.Zero, IntPtr.Zero); // HWND_BROADCAST
                Shutdown();
                return;
            }

            DatabaseService.Instance.Initialize();
            ThemeService.Instance.Initialize();
            Strings.Instance.SetLanguage(DatabaseService.Instance.GetSetting("Language", "zh"));

            var window = new MainWindow();
            // 主题画刷挂在窗口资源上，避免 Application.Resources 冻结导致无法动画。
            ThemeService.Instance.Attach(window);
            _viewModel = new MainViewModel();
            window.DataContext = _viewModel;
            MainWindow = window;

            _viewModel.Initialize(window);
            RestoreWindowPosition(window);
            window.Show();
        }

        /// <summary>首次启动按工作区（排除任务栏）居中，而不是按整块屏幕居中。</summary>
        private static void CenterOnWorkArea(Window window)
        {
            var area = SystemParameters.WorkArea;
            double width = double.IsNaN(window.Width) ? window.ActualWidth : window.Width;
            double height = double.IsNaN(window.Height) ? window.ActualHeight : window.Height;
            window.Left = area.Left + Math.Max(0, (area.Width - width) / 2);
            window.Top = area.Top + Math.Max(0, (area.Height - height) / 2);
        }

        /// <summary>有历史位置时按上次位置显示；位置已落在当前虚拟屏幕之外则回退到居中。</summary>
        private static void RestoreWindowPosition(Window window)
        {
            string leftText = DatabaseService.Instance.GetSetting("WindowLeft", string.Empty);
            string topText = DatabaseService.Instance.GetSetting("WindowTop", string.Empty);
            if (double.TryParse(leftText, NumberStyles.Float, CultureInfo.InvariantCulture, out double left) &&
                double.TryParse(topText, NumberStyles.Float, CultureInfo.InvariantCulture, out double top) &&
                !double.IsNaN(left) && !double.IsInfinity(left) &&
                !double.IsNaN(top) && !double.IsInfinity(top))
            {
                double width = double.IsNaN(window.Width) ? window.ActualWidth : window.Width;
                double height = double.IsNaN(window.Height) ? window.ActualHeight : window.Height;
                double margin = 80;

                // VirtualScreen 覆盖所有显示器，且单位是 WPF 逻辑像素，避免多屏 / DPI 缩放下误判。
                double virtualLeft = SystemParameters.VirtualScreenLeft;
                double virtualTop = SystemParameters.VirtualScreenTop;
                double virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
                double virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;
                bool visible = left + width - margin >= virtualLeft && left + margin <= virtualRight &&
                               top + height - margin >= virtualTop && top + margin <= virtualBottom;
                if (visible)
                {
                    window.Left = left;
                    window.Top = top;
                    return;
                }
            }

            CenterOnWorkArea(window);
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        protected override void OnExit(ExitEventArgs e)
        {
            _viewModel?.SaveState();
            PlaybackService.Instance.Dispose();
            TrayService.Instance.Dispose();
            if (_isPrimaryInstance && _singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
            base.OnExit(e);
        }
    }
}
