using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace stock_market_simulator.Converters;

public class PriceDirectionToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var dir = value as string ?? "neutral";
        return dir switch
        {
            "up" => new SolidColorBrush(Color.FromRgb(46, 125, 50)),
            "down" => new SolidColorBrush(Color.FromRgb(198, 40, 40)),
            _ => new SolidColorBrush(Color.FromRgb(96, 125, 139))
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
