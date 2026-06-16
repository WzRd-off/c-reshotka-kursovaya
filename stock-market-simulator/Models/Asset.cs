namespace stock_market_simulator.Models;

public class Asset
{
    public int Id { get; set; }
    public string Symbol { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal CurrentPrice { get; set; }
    public decimal MarketCap { get; set; }
    public string Description { get; set; } = string.Empty;

    public ICollection<PriceHistory> PriceHistories { get; set; } = [];
    public ICollection<Portfolio> Portfolios { get; set; } = [];
    public ICollection<Transaction> Transactions { get; set; } = [];
    public ICollection<AiRecommendation> AiRecommendations { get; set; } = [];
}
