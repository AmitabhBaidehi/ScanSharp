using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace ScanSharp.UI.Converters
{
    public class MappingConverter : IValueConverter
    {
        public string TrueValue { get; set; }
        public string FalseValue { get; set; }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool cond = true;
            if (value is bool b) cond = b;
            else if (value is int i) cond = i > 0;
            else if (value == null) cond = false;

            string colorCode = cond
                ? (TrueValue  ?? "#000000")
                : (FalseValue ?? "#000000");

            return new SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colorCode));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
