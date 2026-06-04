using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MatrixIPSearchTool.Models;

namespace MatrixIPSearchTool.Converters
{
    [ValueConversion(typeof(bool), typeof(Visibility))]
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
            => value is true ? Visibility.Visible : Visibility.Collapsed;
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => value is Visibility.Visible;
    }

    [ValueConversion(typeof(bool), typeof(Visibility))]
    public class InverseBoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
            => value is false ? Visibility.Visible : Visibility.Collapsed;
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => value is not Visibility.Visible;
    }

    [ValueConversion(typeof(bool), typeof(GridLength))]
    public class BoolToWidthConverter : IValueConverter
    {
        public double TrueWidth  { get; set; } = 380;
        public double FalseWidth { get; set; } = 0;

        public object Convert(object value, Type t, object p, CultureInfo c)
        {
            bool open = value is bool b && b;
            return new GridLength(open ? TrueWidth : FalseWidth);
        }
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => throw new NotSupportedException();
    }

    [ValueConversion(typeof(DeviceStatus), typeof(Brush))]
    public class DeviceStatusToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
        {
            if (value is DeviceStatus status)
            {
                return status switch
                {
                    DeviceStatus.Online        => Application.Current.FindResource("StatusOnline")        as Brush ?? Brushes.Green,
                    DeviceStatus.Uninitialized => Application.Current.FindResource("StatusUninitialized") as Brush ?? Brushes.Yellow,
                    _                          => new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66))
                };
            }
            return Brushes.Gray;
        }
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => throw new NotSupportedException();
    }

    [ValueConversion(typeof(int), typeof(Color))]
    public class PasswordStrengthToColorConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
        {
            int strength = value is int s ? s : 0;
            return strength switch
            {
                0 => Color.FromRgb(0x55, 0x55, 0x55),
                1 => Color.FromRgb(0xE8, 0x11, 0x23),
                2 => Color.FromRgb(0xFF, 0xB9, 0x00),
                3 => Color.FromRgb(0x00, 0xB2, 0x94),
                _ => Color.FromRgb(0x4E, 0xC9, 0x48)
            };
        }
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => throw new NotSupportedException();
    }

    [ValueConversion(typeof(string), typeof(Visibility))]
    public class NullOrEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
            => string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => throw new NotSupportedException();
    }

    [ValueConversion(typeof(bool), typeof(bool))]
    public class InverseBoolConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
            => value is bool b ? !b : true;
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => value is bool b ? !b : true;
    }

    [ValueConversion(typeof(DeviceType), typeof(string))]
    public class DeviceTypeToStringConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
            => value is DeviceType dt ? dt.ToString() : "Unknown";
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => throw new NotSupportedException();
    }

    [ValueConversion(typeof(int), typeof(Visibility))]
    public class IntToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c)
            => value is int i && i > 0 ? Visibility.Visible : Visibility.Collapsed;
        public object ConvertBack(object value, Type t, object p, CultureInfo c)
            => throw new NotSupportedException();
    }
}
