using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace PatchForge.App.Wpf.Converters;

public class BoolToTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is bool b && b ? "Success" : "Failed";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class BoolToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is bool b && b
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#107C10"))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D83B01"));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
