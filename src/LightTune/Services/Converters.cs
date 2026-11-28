using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace LightTune.Services
{
    public class BoolToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = value is bool b && b;
            if (Invert) flag = !flag;
            return flag ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool flag = value is Visibility v && v == Visibility.Visible;
            return Invert ? !flag : flag;
        }
    }

    public class StringToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool hasText = value is string s && !string.IsNullOrEmpty(s);
            if (Invert) hasText = !hasText;
            return hasText ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    public class EqualVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool equal = value != null && parameter != null &&
                         string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
            return equal ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    public class FillWidthConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length < 3) return 0d;
            double width = values[0] is double w && !double.IsNaN(w) ? w : 0d;
            double current = values[1] is double v ? v : 0d;
            double max = values[2] is double m && m > 0 ? m : 1d;
            double ratio = Math.Max(0, Math.Min(1, current / max));
            return width * ratio;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            return null;
        }
    }
}
