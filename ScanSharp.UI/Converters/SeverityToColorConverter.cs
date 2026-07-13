using ScanSharp.Core.Models;
using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace ScanSharp.UI.Converters
{
    public class SeverityToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Severity severity)
            {
                switch (severity)
                {
                    case Severity.Critical:
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DC2626")); // Red
                    case Severity.High:
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EA580C")); // Orange
                    case Severity.Medium:
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FEF08A")); // Yellow
                    case Severity.Low:
                        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F3F4F6")); // Grey
                    default:
                        return Brushes.White;
                }
            }
            return Brushes.White;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
