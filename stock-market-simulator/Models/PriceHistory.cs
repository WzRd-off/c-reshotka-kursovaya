namespace stock_market_simulator.Models;

public class PriceHistory
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public DateTime Timestamp { get; set; }
    public decimal Open { get; set; }
    public decimal High { get; set; }
    public decimal Low { get; set; }
    public decimal Close { get; set; }
    public decimal Volume { get; set; }

    public Asset Asset { get; set; } = null!;
}
