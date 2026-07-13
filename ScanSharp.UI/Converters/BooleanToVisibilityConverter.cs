using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ScanSharp.UI.Converters
{
    public class BooleanToVisibilityConverter : IValueConverter
    {
        public bool Inverse { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isShown = false;
            if (value is bool b) isShown = b;
            else if (value is int i) isShown = i > 0;
            
            if (Inverse) return isShown ? Visibility.Collapsed : Visibility.Visible;
            return isShown ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
