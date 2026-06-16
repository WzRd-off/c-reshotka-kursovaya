namespace stock_market_simulator.ViewModels;

public class TransactionItemViewModel
{
    public int Id { get; init; }
    public string Symbol { get; init; } = "";
    public string Type { get; init; } = "";
    public decimal Price { get; init; }
    public decimal Quantity { get; init; }
    public DateTime Timestamp { get; init; }
    public decimal Profit { get; init; }
}
