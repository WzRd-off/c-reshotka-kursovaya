using CommunityToolkit.Mvvm.ComponentModel;

namespace stock_market_simulator.ViewModels;

public partial class PortfolioItemViewModel : ObservableObject
{
    public string Symbol { get; init; } = "";
    public string Name { get; init; } = "";

    [ObservableProperty]
    private decimal _quantity;

    [ObservableProperty]
    private decimal _averageBuyPrice;

    [ObservableProperty]
    private decimal _marketValue;

    [ObservableProperty]
    private decimal _unrealizedPnL;

    [ObservableProperty]
    private decimal _pnLPercent;

    [ObservableProperty]
    private bool _isPositive;
}
