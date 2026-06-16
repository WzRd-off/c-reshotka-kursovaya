using Microsoft.EntityFrameworkCore;
using stock_market_simulator.Models;
using stock_market_simulator.Services;

namespace stock_market_simulator.Database;

public static class DbInitializer
{
    public static async Task InitializeAsync(AppDbContext context)
    {
        await context.Database.EnsureCreatedAsync();

        if (await context.Assets.AnyAsync())
            return;

        var seedAssets = new[]
        {
            new Asset { Symbol = "BTC", Name = "Bitcoin", Type = "Crypto", CurrentPrice = 65000m, MarketCap = 1_200_000_000_000m, Description = "Криптовалюта Bitcoin" },
            new Asset { Symbol = "ETH", Name = "Ethereum", Type = "Crypto", CurrentPrice = 3200m, MarketCap = 380_000_000_000m, Description = "Криптовалюта Ethereum" },
            new Asset { Symbol = "AAPL", Name = "Apple Inc.", Type = "Stock", CurrentPrice = 195m, MarketCap = 3_000_000_000_000m, Description = "Акції Apple" },
            new Asset { Symbol = "TSLA", Name = "Tesla Inc.", Type = "Stock", CurrentPrice = 245m, MarketCap = 780_000_000_000m, Description = "Акції Tesla" },
            new Asset { Symbol = "MSFT", Name = "Microsoft Corp.", Type = "Stock", CurrentPrice = 420m, MarketCap = 3_100_000_000_000m, Description = "Акції Microsoft" },
        };

        context.Assets.AddRange(seedAssets);
        await context.SaveChangesAsync();

        var random = new Random(42);
        var now = DateTime.UtcNow;

        foreach (var asset in seedAssets)
        {
            var price = asset.CurrentPrice;
            for (var i = 60; i >= 1; i--)
            {
                var epsilon = MarketSimulatorService.GenerateStandardNormal(random);
                const double mu = 0.08;
                const double sigma = 0.25;
                const double deltaT = 1.0 / (252 * 6.5 * 3600);
                var drift = (mu - 0.5 * sigma * sigma) * deltaT;
                var diffusion = sigma * epsilon * Math.Sqrt(deltaT);
                var factor = (decimal)Math.Exp(drift + diffusion);
                var open = price;
                price = Math.Max(0.01m, price / factor);
                var close = price;
                var high = Math.Max(open, close) * (1 + (decimal)random.NextDouble() * 0.002m);
                var low = Math.Min(open, close) * (1 - (decimal)random.NextDouble() * 0.002m);

                context.PriceHistories.Add(new PriceHistory
                {
                    AssetId = asset.Id,
                    Timestamp = now.AddSeconds(-i),
                    Open = open,
                    High = high,
                    Low = low,
                    Close = close,
                    Volume = (decimal)(random.NextDouble() * 1_000_000 + 10_000)
                });
            }
        }

        await context.SaveChangesAsync();
    }
}
