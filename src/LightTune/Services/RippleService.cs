using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace LightTune.Services
{
    public static class RippleService
    {
        public static void Show(Canvas layer, Point center)
        {
            if (layer == null) return;

            // RenderTransformOrigin=0.5 才是相对自身中心；ScaleTransform 的 CenterX/Y 是绝对像素。
            var transform = new ScaleTransform(0.2, 0.2);
            var ellipse = new Ellipse
            {
                Width = 20,
                Height = 20,
                Fill = ThemeService.Instance.Brush("RippleFillBrush"),
                Stroke = ThemeService.Instance.Brush("RippleBorderBrush"),
                StrokeThickness = 2,
                RenderTransform = transform,
                RenderTransformOrigin = new Point(0.5, 0.5),
                IsHitTestVisible = false
            };
            Canvas.SetLeft(ellipse, center.X - 10);
            Canvas.SetTop(ellipse, center.Y - 10);
            layer.Children.Add(ellipse);

            var duration = TimeSpan.FromMilliseconds(520);
            var scaleX = new DoubleAnimation(0.2, 4.5, duration) { EasingFunction = new CubicEase() };
            var scaleY = new DoubleAnimation(0.2, 4.5, duration) { EasingFunction = new CubicEase() };
            var opacity = new DoubleAnimation(0.85, 0, duration) { EasingFunction = new CubicEase() };
            opacity.Completed += (s, e) => layer.Children.Remove(ellipse);

            transform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
            ellipse.BeginAnimation(UIElement.OpacityProperty, opacity);
        }

        public static void ShowAt(FrameworkElement source, MouseEventArgs e)
        {
            var window = Window.GetWindow(source);
            if (window == null) return;

            var root = window.FindName("Root") as FrameworkElement;
            var layer = window.FindName("RippleLayer") as Canvas;
            if (root == null || layer == null) return;

            Show(layer, e.GetPosition(root));
        }

        public static void ShowAtMouse(FrameworkElement source)
        {
            var window = Window.GetWindow(source);
            if (window == null) return;

            var root = window.FindName("Root") as FrameworkElement;
            var layer = window.FindName("RippleLayer") as Canvas;
            if (root == null || layer == null) return;

            Show(layer, Mouse.PrimaryDevice.GetPosition(root));
        }
    }
}
