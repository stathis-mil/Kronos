using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Kronos.Converters
{
    public class StatusToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string status)
            {
                return status == "completed" 
                    ? new SolidColorBrush(Color.FromRgb(76, 175, 80)) // Green
                    : new SolidColorBrush(Color.FromRgb(225, 29, 72)); // Red
            }
            return new SolidColorBrush(Colors.White);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}

