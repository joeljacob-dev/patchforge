using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using PatchForge.App.Wpf.ViewModels;

namespace PatchForge.App.Wpf.Converters;

public class StepVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is InstallationStep step && parameter is string param)
        {
            var targetStep = (InstallationStep)Enum.Parse(typeof(InstallationStep), param);
            return step == targetStep ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
