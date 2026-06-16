using CommunityToolkit.Mvvm.ComponentModel;

namespace stock_market_simulator.ViewModels;

public partial class AssetItemViewModel : ObservableObject
{
    public int Id { get; init; }
    public string Symbol { get; init; } = "";
    public string Name { get; init; } = "";
    public string Type { get; init; } = "";

    [ObservableProperty]
    private decimal _currentPrice;

    [ObservableProperty]
    private string _priceDirection = "neutral";

    public void UpdatePrice(decimal newPrice)
    {
        if (newPrice > CurrentPrice)
            PriceDirection = "up";
        else if (newPrice < CurrentPrice)
            PriceDirection = "down";
        else
            PriceDirection = "neutral";

        CurrentPrice = newPrice;
    }
}
