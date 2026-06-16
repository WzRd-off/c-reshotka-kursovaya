namespace stock_market_simulator.Services;

public class TechnicalAnalysisService
{
    public IReadOnlyList<decimal> CalculateSma(IReadOnlyList<decimal> closes, int period = 20)
    {
        if (closes.Count < period)
            return [];

        var result = new List<decimal>(closes.Count - period + 1);
        for (var t = period - 1; t < closes.Count; t++)
        {
            decimal sum = 0;
            for (var i = 0; i < period; i++)
                sum += closes[t - i];
            result.Add(sum / period);
        }
        return result;
    }

    public IReadOnlyList<decimal> CalculateEma(IReadOnlyList<decimal> closes, int period = 12)
    {
        if (closes.Count < period)
            return [];

        var alpha = 2m / (period + 1);
        decimal sum = 0;
        for (var i = 0; i < period; i++)
            sum += closes[i];
        var ema = sum / period;
        var result = new List<decimal> { ema };

        for (var t = period; t < closes.Count; t++)
        {
            ema = closes[t] * alpha + ema * (1 - alpha);
            result.Add(ema);
        }
        return result;
    }

    public IReadOnlyList<decimal> CalculateRsi(IReadOnlyList<decimal> closes, int period = 14)
    {
        if (closes.Count <= period)
            return [];

        var gains = new List<decimal>();
        var losses = new List<decimal>();
        for (var i = 1; i < closes.Count; i++)
        {
            var change = closes[i] - closes[i - 1];
            gains.Add(change > 0 ? change : 0);
            losses.Add(change < 0 ? -change : 0);
        }

        decimal avgGain = gains.Take(period).Average();
        decimal avgLoss = losses.Take(period).Average();
        var rsiValues = new List<decimal>();

        decimal Rsi(decimal gain, decimal loss) =>
            loss == 0 ? 100 : 100 - 100 / (1 + gain / loss);

        rsiValues.Add(Rsi(avgGain, avgLoss));

        for (var t = period; t < gains.Count; t++)
        {
            avgGain = (avgGain * (period - 1) + gains[t]) / period;
            avgLoss = (avgLoss * (period - 1) + losses[t]) / period;
            rsiValues.Add(Rsi(avgGain, avgLoss));
        }

        return rsiValues;
    }

    public decimal? GetLatestSma(IReadOnlyList<decimal> closes, int period = 20)
    {
        var sma = CalculateSma(closes, period);
        return sma.Count > 0 ? sma[^1] : null;
    }

    public decimal? GetLatestEma(IReadOnlyList<decimal> closes, int period = 12)
    {
        var ema = CalculateEma(closes, period);
        return ema.Count > 0 ? ema[^1] : null;
    }

    public decimal? GetLatestRsi(IReadOnlyList<decimal> closes, int period = 14)
    {
        var rsi = CalculateRsi(closes, period);
        return rsi.Count > 0 ? rsi[^1] : null;
    }
}
