using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using PatchForge.Core.Packaging;

namespace PatchForge.App.Wpf.Converters;

public class TrustLevelToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is RepositoryTrustLevel level)
        {
            return level switch
            {
                RepositoryTrustLevel.Official => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#107C10")),
                RepositoryTrustLevel.Trusted => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0078D4")),
                RepositoryTrustLevel.Unknown => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFB900")),
                RepositoryTrustLevel.Revoked => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D83B01")),
                _ => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#606060"))
            };
        }
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#606060"));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
