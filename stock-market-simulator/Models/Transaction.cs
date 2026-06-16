namespace stock_market_simulator.Models;

public class Transaction
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public string Type { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Quantity { get; set; }
    public DateTime Timestamp { get; set; }
    public decimal Profit { get; set; }

    public Asset Asset { get; set; } = null!;
}
