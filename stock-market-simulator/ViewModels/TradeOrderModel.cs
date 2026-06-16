namespace stock_market_simulator.ViewModels;

public class TradeOrderModel
{
    public string Operation { get; set; } = "Buy";
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal Balance { get; set; }
    public decimal HoldingQuantity { get; set; }
}
