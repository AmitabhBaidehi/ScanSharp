using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ScanSharp.UI.Converters
{
    public class ValueToVisibilityConverter : IValueConverter
    {
        public bool Inverse { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isVisible = false;

            if (value is bool b) isVisible = b;
            else if (value is int i) isVisible = i > 0;
            else if (value is string s) isVisible = !string.IsNullOrEmpty(s);
            else if (value != null) isVisible = true;

            if (parameter != null && value != null)
            {
                // If parameter is "0", we check for equality
                if (parameter.ToString() == "0")
                    isVisible = value.ToString() == "0";
                else if (parameter.ToString() == "NotEmpty")
                    isVisible = !string.IsNullOrEmpty(value.ToString());
            }

            if (Inverse) isVisible = !isVisible;

            return isVisible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
