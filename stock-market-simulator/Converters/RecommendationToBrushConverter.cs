using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace stock_market_simulator.Converters;

public class RecommendationToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var rec = (value as string ?? "").ToUpperInvariant();
        return rec switch
        {
            "BUY" => new SolidColorBrush(Color.FromRgb(46, 125, 50)),
            "SELL" => new SolidColorBrush(Color.FromRgb(198, 40, 40)),
            _ => new SolidColorBrush(Color.FromRgb(255, 160, 0))
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
