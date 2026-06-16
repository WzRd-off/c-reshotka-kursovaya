namespace stock_market_simulator.Models;

public class Portfolio
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public decimal Quantity { get; set; }
    public decimal AverageBuyPrice { get; set; }
    public decimal TotalInvested { get; set; }

    public Asset Asset { get; set; } = null!;
}
