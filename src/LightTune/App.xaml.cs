using System;
using System.Windows;
using LightTune.Localization;
using LightTune.Services;
using LightTune.ViewModels;

namespace LightTune
{
    public partial class App : Application
    {
        private MainViewModel _viewModel;

        private void Application_Startup(object sender, StartupEventArgs e)
        {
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
            CenterOnWorkArea(window);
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

        protected override void OnExit(ExitEventArgs e)
        {
            _viewModel?.SaveState();
            TrayService.Instance.Dispose();
            base.OnExit(e);
        }
    }
}
