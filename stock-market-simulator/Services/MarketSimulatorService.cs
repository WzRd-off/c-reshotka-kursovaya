using Microsoft.EntityFrameworkCore;
using Serilog;
using stock_market_simulator.Database;
using stock_market_simulator.Models;

namespace stock_market_simulator.Services;

public sealed class MarketSimulatorService : IAsyncDisposable
{
    private readonly AppDbContext _db;
    private readonly Random _random = new();
    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;
    private readonly object _simLock = new();

    private const double Mu = 0.08;
    private const double Sigma = 0.25;
    private const double DeltaT = 1.0 / (252 * 6.5 * 3600);

    public event Action<int, decimal, decimal, DateTime>? PriceUpdated;

    public MarketSimulatorService(AppDbContext db) => _db = db;

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        _ = RunLoopAsync(_cts.Token);
        Log.Information("Симулятор ринку запущено");
    }

    public static double GenerateStandardNormal(Random random)
    {
        double u1, u2;
        do { u1 = random.NextDouble(); } while (u1 <= 0);
        do { u2 = random.NextDouble(); } while (u2 <= 0);
        return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
    }

    private async Task RunLoopAsync(CancellationToken token)
    {
        while (_timer != null && await _timer.WaitForNextTickAsync(token))
        {
            try
            {
                await TickAsync(token);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Помилка оновлення цін симулятора");
            }
        }
    }

    private async Task TickAsync(CancellationToken token)
    {
        List<Asset> assets;
        lock (_simLock)
        {
            assets = _db.Assets.AsNoTracking().ToList();
        }

        foreach (var asset in assets)
        {
            var epsilon = GenerateStandardNormal(_random);
            var drift = (Mu - 0.5 * Sigma * Sigma) * DeltaT;
            var diffusion = Sigma * epsilon * Math.Sqrt(DeltaT);
            var oldPrice = asset.CurrentPrice;
            var newPrice = Math.Max(0.01m, oldPrice * (decimal)Math.Exp(drift + diffusion));
            var high = Math.Max(oldPrice, newPrice) * (1 + (decimal)_random.NextDouble() * 0.001m);
            var low = Math.Min(oldPrice, newPrice) * (1 - (decimal)_random.NextDouble() * 0.001m);
            var volume = (decimal)(_random.NextDouble() * 500_000 + 1_000);

            var tracked = await _db.Assets.FirstOrDefaultAsync(a => a.Id == asset.Id, token);
            if (tracked == null) continue;

            var tickTime = DateTime.UtcNow;
            tracked.CurrentPrice = newPrice;
            _db.PriceHistories.Add(new PriceHistory
            {
                AssetId = asset.Id,
                Timestamp = tickTime,
                Open = oldPrice,
                High = high,
                Low = low,
                Close = newPrice,
                Volume = volume
            });

            await _db.SaveChangesAsync(token);
            PriceUpdated?.Invoke(asset.Id, oldPrice, newPrice, tickTime);

            var cutoff = DateTime.UtcNow.AddHours(-2);
            var oldRows = await _db.PriceHistories
                .Where(p => p.AssetId == asset.Id && p.Timestamp < cutoff)
                .OrderBy(p => p.Timestamp)
                .Take(100)
                .ToListAsync(token);
            if (oldRows.Count > 0)
            {
                _db.PriceHistories.RemoveRange(oldRows);
                await _db.SaveChangesAsync(token);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        _timer?.Dispose();
        _cts?.Dispose();
        await Task.CompletedTask;
    }
}
