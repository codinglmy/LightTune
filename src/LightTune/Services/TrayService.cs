using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows;
using System.Windows.Forms;
using LightTune.Localization;

namespace LightTune.Services
{
    public sealed class TrayService
    {
        private static readonly TrayService _instance = new TrayService();

        private NotifyIcon _notify;
        private ContextMenuStrip _menu;
        private Window _window;
        private Action _togglePlay;
        private Action _exit;

        public static TrayService Instance => _instance;

        private TrayService()
        {
        }

        public void Initialize(Window window, Action togglePlay, Action exit)
        {
            if (_notify != null) return;
            _window = window;
            _togglePlay = togglePlay;
            _exit = exit;

            // 托盘图标常驻：软件一启动就显示，与「关闭应用后继续播放」开关无关。
            // 只有真正退出程序（Dispose）时才移除图标。
            _notify = new NotifyIcon
            {
                Icon = CreateIcon(),
                Text = Strings.Instance.AppTitle,
                Visible = true
            };

            _menu = new ContextMenuStrip();
            _menu.Items.Add(Strings.Instance.TrayOpen, null, (s, e) => ShowWindow());
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(Strings.Instance.TrayPlayPause, null, (s, e) => _togglePlay?.Invoke());
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(Strings.Instance.TrayExit, null, (s, e) => _exit?.Invoke());
            _notify.ContextMenuStrip = _menu;
            _notify.DoubleClick += (s, e) => ShowWindow();

            // 界面语言切换后，托盘提示与菜单文案一并跟随软件标题。
            Strings.Instance.PropertyChanged += Strings_PropertyChanged;
        }

        private void Strings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_notify == null || _menu == null) return;
            _notify.Text = Strings.Instance.AppTitle;
            _menu.Items[0].Text = Strings.Instance.TrayOpen;
            _menu.Items[2].Text = Strings.Instance.TrayPlayPause;
            _menu.Items[4].Text = Strings.Instance.TrayExit;
        }

        public void ShowIcon()
        {
            if (_notify != null) _notify.Visible = true;
        }

        public void HideIcon()
        {
            if (_notify != null) _notify.Visible = false;
        }

        public void ShowWindow()
        {
            if (_window == null) return;
            _window.Show();
            if (_window.WindowState == WindowState.Minimized)
                _window.WindowState = WindowState.Normal;
            _window.Activate();
            // 图标常驻，从托盘唤回窗口后不隐藏。
        }

        private static Icon CreateIcon()
        {
            // 优先使用与应用图标相同的 App.ico（随 exe 一起输出），保证任务栏/托盘一致；
            // 文件缺失时回退到代码绘制的占位图标，避免托盘完全没有图标。
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "App.ico");
                if (File.Exists(path))
                {
                    var fileIcon = new Icon(path, 16, 16);
                    return fileIcon;
                }
            }
            catch
            {
                // 文件损坏或尺寸不受支持时走下面的回退。
            }

            using (var bitmap = new Bitmap(16, 16))
            {
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.Transparent);
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.FillEllipse(new SolidBrush(Color.FromArgb(0x3F, 0x51, 0xB5)), 1, 1, 14, 14);
                    graphics.FillEllipse(Brushes.White, 6, 6, 4, 4);
                }
                return Icon.FromHandle(bitmap.GetHicon());
            }
        }

        public void Dispose()
        {
            Strings.Instance.PropertyChanged -= Strings_PropertyChanged;
            if (_notify == null) return;
            _notify.Visible = false;
            _notify.Dispose();
            _notify = null;
            _menu = null;
        }
    }
}
