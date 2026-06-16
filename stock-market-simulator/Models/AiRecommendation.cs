namespace stock_market_simulator.Models;

public class AiRecommendation
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public string Recommendation { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }

    public Asset Asset { get; set; } = null!;
}
