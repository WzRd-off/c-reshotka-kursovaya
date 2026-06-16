using Microsoft.EntityFrameworkCore;
using Serilog;
using stock_market_simulator.Database;
using stock_market_simulator.Models;

namespace stock_market_simulator.Services;

public class TradeService
{
    private readonly AppDbContext _db;
    private readonly AppStateService _state;
    private readonly SemaphoreSlim _tradeLock = new(1, 1);

    public TradeService(AppDbContext db, AppStateService state)
    {
        _db = db;
        _state = state;
    }

    public async Task<(bool Success, string Message)> BuyAsync(int assetId, decimal quantity, decimal price)
    {
        await _tradeLock.WaitAsync();
        var cost = quantity * price;
        try
        {
            if (!_state.TryDebit(cost))
                return (false, "Недостатньо коштів на балансі.");

            var position = await _db.Portfolios.FirstOrDefaultAsync(p => p.AssetId == assetId);
            if (position == null)
            {
                position = new Portfolio
                {
                    AssetId = assetId,
                    Quantity = quantity,
                    AverageBuyPrice = price,
                    TotalInvested = quantity * price
                };
                _db.Portfolios.Add(position);
            }
            else
            {
                var newAvg = (position.Quantity * position.AverageBuyPrice + quantity * price)
                    / (position.Quantity + quantity);
                position.Quantity += quantity;
                position.AverageBuyPrice = newAvg;
                position.TotalInvested = position.Quantity * position.AverageBuyPrice;
            }

            _db.Transactions.Add(new Transaction
            {
                AssetId = assetId,
                Type = "Buy",
                Price = price,
                Quantity = quantity,
                Timestamp = DateTime.UtcNow,
                Profit = 0
            });

            await _db.SaveChangesAsync();
            Log.Information("Купівля: актив {AssetId}, кількість {Qty}, ціна {Price}", assetId, quantity, price);
            return (true, "Угоду купівлі виконано.");
        }
        catch (Exception ex)
        {
            _state.Credit(cost);
            Log.Error(ex, "Помилка купівлі");
            return (false, ex.Message);
        }
        finally
        {
            _tradeLock.Release();
        }
    }

    public async Task<(bool Success, string Message, decimal Profit)> SellAsync(int assetId, decimal quantity, decimal price)
    {
        await _tradeLock.WaitAsync();
        try
        {
            return await SellCoreAsync(assetId, quantity, price);
        }
        finally
        {
            _tradeLock.Release();
        }
    }

    private async Task<(bool Success, string Message, decimal Profit)> SellCoreAsync(int assetId, decimal quantity, decimal price)
    {
        var position = await _db.Portfolios.FirstOrDefaultAsync(p => p.AssetId == assetId);
        if (position == null || position.Quantity < quantity)
            return (false, "Недостатня кількість активу в портфелі.", 0);

        var profit = quantity * (price - position.AverageBuyPrice);
        position.Quantity -= quantity;
        position.TotalInvested = position.Quantity * position.AverageBuyPrice;

        if (position.Quantity == 0)
            _db.Portfolios.Remove(position);

        _db.Transactions.Add(new Transaction
        {
            AssetId = assetId,
            Type = "Sell",
            Price = price,
            Quantity = quantity,
            Timestamp = DateTime.UtcNow,
            Profit = profit
        });

        var proceeds = quantity * price;
        _state.Credit(proceeds);
        await _db.SaveChangesAsync();
        Log.Information("Продаж: актив {AssetId}, кількість {Qty}, прибуток {Profit}", assetId, quantity, profit);
        return (true, "Угоду продажу виконано.", profit);
    }

    public static (decimal UnrealizedPnL, decimal PnLPercent) CalculateMetrics(decimal quantity, decimal avgPrice, decimal currentPrice)
    {
        var invested = quantity * avgPrice;
        if (invested == 0) return (0, 0);
        var current = quantity * currentPrice;
        var pnl = current - invested;
        var pct = pnl / invested * 100;
        return (pnl, pct);
    }
}
