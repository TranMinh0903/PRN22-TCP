using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WpfClient
{
    public class ChatItem
    {
        public string? Content { get; set; }
        public string? FileName { get; set; }
        public bool IsMessage { get; set; }
        public bool IsImage { get; set; }
        public bool IsFile { get; set; }
    }

    public class BooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return (value is bool b && b) ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}