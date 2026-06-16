using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentValidation;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.Painting.Effects;
using Microsoft.EntityFrameworkCore;
using Serilog;
using SkiaSharp;
using stock_market_simulator.Database;
using stock_market_simulator.Models;
using stock_market_simulator.Services;
using stock_market_simulator.Validators;

namespace stock_market_simulator.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly AppDbContext _db;
    private readonly TradeService _tradeService;
    private readonly TechnicalAnalysisService _analysis;
    private readonly GeminiAiService _gemini;
    private readonly MarketSimulatorService _simulator;
    private readonly AppStateService _state;
    private readonly TradeOrderValidator _validator = new();
    private readonly Dispatcher _dispatcher;
    private List<TransactionItemViewModel> _allTransactions = [];

    private const int MaxChartPoints = 120;
    private int? _chartAssetId;
    private readonly List<decimal> _chartCloses = [];
    private readonly List<DateTime> _chartTimestamps = [];
    private readonly ObservableCollection<ObservablePoint> _pricePoints = [];
    private readonly ObservableCollection<ObservablePoint> _smaPoints = [];
    private readonly ObservableCollection<ObservablePoint> _emaPoints = [];
    private readonly ObservableCollection<ObservablePoint> _rsiPoints = [];
    private readonly ObservableCollection<ObservablePoint> _rsi30Points = [];
    private readonly ObservableCollection<ObservablePoint> _rsi70Points = [];
    private bool _chartSeriesInitialized;

    public ObservableCollection<AssetItemViewModel> Assets { get; } = [];
    public ObservableCollection<PortfolioItemViewModel> PortfolioItems { get; } = [];
    public ObservableCollection<TransactionItemViewModel> FilteredTransactions { get; } = [];

    [ObservableProperty]
    private AssetItemViewModel? _selectedAsset;

    [ObservableProperty]
    private decimal _tradeQuantity = 1;

    [ObservableProperty]
    private decimal _balance;

    [ObservableProperty]
    private string _statusMessage = "";

    [ObservableProperty]
    private string _validationMessage = "";

    [ObservableProperty]
    private string _filterSymbol = "Усі";

    [ObservableProperty]
    private string _filterType = "Усі";

    [ObservableProperty]
    private string _aiRecommendation = "";

    [ObservableProperty]
    private string _aiExplanation = "";

    [ObservableProperty]
    private bool _isAiLoading;

    [ObservableProperty]
    private ISeries[] _priceSeries = [];

    [ObservableProperty]
    private ISeries[] _rsiSeries = [];

    [ObservableProperty]
    private Axis[] _priceXAxes = [new Axis { Labeler = v => DateTime.UnixEpoch.AddSeconds(v).ToLocalTime().ToString("HH:mm:ss") }];

    [ObservableProperty]
    private Axis[] _priceYAxes = [new Axis { Labeler = v => v.ToString("N2") }];

    [ObservableProperty]
    private Axis[] _rsiXAxes = [new Axis { Labeler = v => DateTime.UnixEpoch.AddSeconds(v).ToLocalTime().ToString("HH:mm:ss") }];

    [ObservableProperty]
    private Axis[] _rsiYAxes =
    [
        new Axis
        {
            MinLimit = 0,
            MaxLimit = 100,
            Labeler = v => v.ToString("N0")
        }
    ];

    public ObservableCollection<string> FilterSymbols { get; } = ["Усі"];
    public ObservableCollection<string> FilterTypes { get; } = ["Усі", "Buy", "Sell"];

    public MainViewModel(
        AppDbContext db,
        TradeService tradeService,
        TechnicalAnalysisService analysis,
        GeminiAiService gemini,
        MarketSimulatorService simulator,
        AppStateService state)
    {
        _db = db;
        _tradeService = tradeService;
        _analysis = analysis;
        _gemini = gemini;
        _simulator = simulator;
        _state = state;
        _dispatcher = Application.Current.Dispatcher;
        Balance = state.Balance;
        state.BalanceChanged += b => RunOnUi(() => Balance = b);
        _simulator.PriceUpdated += OnPriceUpdated;
    }

    public async Task InitializeAsync()
    {
        await LoadAssetsAsync();
        await RefreshPortfolioAsync();
        await RefreshTransactionsAsync();
        if (Assets.Count > 0)
            SelectedAsset = Assets[0];
    }

    partial void OnSelectedAssetChanged(AssetItemViewModel? value) =>
        _ = LoadChartFromHistoryAsync();

    partial void OnFilterSymbolChanged(string value) => ApplyTransactionFilter();
    partial void OnFilterTypeChanged(string value) => ApplyTransactionFilter();

    private void OnPriceUpdated(int assetId, decimal oldPrice, decimal newPrice, DateTime timestamp)
    {
        RunOnUi(() =>
        {
            var item = Assets.FirstOrDefault(a => a.Id == assetId);
            item?.UpdatePrice(newPrice);
            if (SelectedAsset?.Id == assetId)
                AppendPricePoint(newPrice, timestamp);
            RefreshPortfolioPrices();
        });
    }

    private void RefreshPortfolioPrices()
    {
        foreach (var p in PortfolioItems)
        {
            var asset = Assets.FirstOrDefault(a => a.Symbol == p.Symbol);
            if (asset == null) continue;
            var (pnl, pct) = TradeService.CalculateMetrics(p.Quantity, p.AverageBuyPrice, asset.CurrentPrice);
            p.MarketValue = p.Quantity * asset.CurrentPrice;
            p.UnrealizedPnL = pnl;
            p.PnLPercent = pct;
            p.IsPositive = pnl >= 0;
        }
    }

    private async Task LoadAssetsAsync()
    {
        var entities = await _db.Assets.OrderBy(a => a.Symbol).ToListAsync();
        RunOnUi(() =>
        {
            Assets.Clear();
            FilterSymbols.Clear();
            FilterSymbols.Add("Усі");
            foreach (var e in entities)
            {
                Assets.Add(new AssetItemViewModel
                {
                    Id = e.Id,
                    Symbol = e.Symbol,
                    Name = e.Name,
                    Type = e.Type,
                    CurrentPrice = e.CurrentPrice
                });
                FilterSymbols.Add(e.Symbol);
            }
        });
    }

    private async Task LoadChartFromHistoryAsync()
    {
        if (SelectedAsset == null) return;

        var history = await _db.PriceHistories
            .Where(p => p.AssetId == SelectedAsset.Id)
            .OrderBy(p => p.Timestamp)
            .Take(MaxChartPoints)
            .ToListAsync();

        RunOnUi(() =>
        {
            _chartAssetId = SelectedAsset.Id;
            _chartCloses.Clear();
            _chartTimestamps.Clear();
            _pricePoints.Clear();

            foreach (var h in history)
            {
                _chartCloses.Add(h.Close);
                _chartTimestamps.Add(h.Timestamp);
                _pricePoints.Add(new ObservablePoint(ToChartX(h.Timestamp), (double)h.Close));
            }

            EnsureChartSeries();
            UpdateIndicatorSeries();
        });
    }

    private void AppendPricePoint(decimal close, DateTime timestamp)
    {
        if (SelectedAsset == null || _chartAssetId != SelectedAsset.Id)
            return;

        _chartCloses.Add(close);
        _chartTimestamps.Add(timestamp);
        _pricePoints.Add(new ObservablePoint(ToChartX(timestamp), (double)close));
        TrimChartData();
        UpdateIndicatorSeries();
    }

    private void TrimChartData()
    {
        while (_chartCloses.Count > MaxChartPoints)
        {
            _chartCloses.RemoveAt(0);
            _chartTimestamps.RemoveAt(0);
            _pricePoints.RemoveAt(0);
        }
    }

    private void EnsureChartSeries()
    {
        if (_chartSeriesInitialized) return;
        _chartSeriesInitialized = true;

        PriceSeries =
        [
            new LineSeries<ObservablePoint>
            {
                Name = "Ціна",
                Values = _pricePoints,
                Stroke = new SolidColorPaint(SKColors.SteelBlue) { StrokeThickness = 2 },
                GeometrySize = 0,
                LineSmoothness = 0
            },
            new LineSeries<ObservablePoint>
            {
                Name = "SMA(20)",
                Values = _smaPoints,
                Stroke = new SolidColorPaint(SKColors.DodgerBlue) { StrokeThickness = 2 },
                GeometrySize = 0,
                LineSmoothness = 0
            },
            new LineSeries<ObservablePoint>
            {
                Name = "EMA(12)",
                Values = _emaPoints,
                Stroke = new SolidColorPaint(SKColors.Orange) { StrokeThickness = 2 },
                GeometrySize = 0,
                LineSmoothness = 0
            }
        ];

        RsiSeries =
        [
            new LineSeries<ObservablePoint>
            {
                Name = "RSI(14)",
                Values = _rsiPoints,
                Stroke = new SolidColorPaint(SKColors.MediumPurple) { StrokeThickness = 2 },
                GeometrySize = 0,
                LineSmoothness = 0
            },
            new LineSeries<ObservablePoint>
            {
                Name = "30",
                Values = _rsi30Points,
                Stroke = new SolidColorPaint(SKColors.Gray)
                {
                    StrokeThickness = 1,
                    PathEffect = new DashEffect([4, 4])
                },
                GeometrySize = 0,
                LineSmoothness = 0
            },
            new LineSeries<ObservablePoint>
            {
                Name = "70",
                Values = _rsi70Points,
                Stroke = new SolidColorPaint(SKColors.Gray)
                {
                    StrokeThickness = 1,
                    PathEffect = new DashEffect([4, 4])
                },
                GeometrySize = 0,
                LineSmoothness = 0
            }
        ];
    }

    private void UpdateIndicatorSeries()
    {
        _smaPoints.Clear();
        _emaPoints.Clear();
        _rsiPoints.Clear();
        _rsi30Points.Clear();
        _rsi70Points.Clear();

        if (_chartCloses.Count == 0) return;

        var sma = _analysis.CalculateSma(_chartCloses, 20);
        var ema = _analysis.CalculateEma(_chartCloses, 12);
        var rsi = _analysis.CalculateRsi(_chartCloses, 14);

        FillIndicatorPoints(_smaPoints, sma, 20);
        FillIndicatorPoints(_emaPoints, ema, 12);
        FillIndicatorPoints(_rsiPoints, rsi, 14);

        foreach (var p in _rsiPoints)
        {
            _rsi30Points.Add(new ObservablePoint(p.X, 30));
            _rsi70Points.Add(new ObservablePoint(p.X, 70));
        }
    }

    private void FillIndicatorPoints(ObservableCollection<ObservablePoint> target, IReadOnlyList<decimal> values, int period)
    {
        if (values.Count == 0) return;
        var offset = _chartCloses.Count - values.Count;
        for (var i = 0; i < values.Count; i++)
        {
            var idx = offset + i;
            target.Add(new ObservablePoint(ToChartX(_chartTimestamps[idx]), (double)values[i]));
        }
    }

    private static double ToChartX(DateTime timestamp) =>
        (timestamp.ToUniversalTime() - DateTime.UnixEpoch).TotalSeconds;

    [RelayCommand]
    private async Task BuyAsync()
    {
        if (SelectedAsset == null) return;
        if (!await ValidateTradeAsync("Buy")) return;

        var result = await _tradeService.BuyAsync(SelectedAsset.Id, TradeQuantity, SelectedAsset.CurrentPrice);
        StatusMessage = result.Message;
        if (result.Success)
        {
            await RefreshPortfolioAsync();
            await RefreshTransactionsAsync();
        }
    }

    [RelayCommand]
    private async Task SellAsync()
    {
        if (SelectedAsset == null) return;
        if (!await ValidateTradeAsync("Sell")) return;

        var result = await _tradeService.SellAsync(SelectedAsset.Id, TradeQuantity, SelectedAsset.CurrentPrice);
        StatusMessage = result.Message;
        if (result.Success)
        {
            await RefreshPortfolioAsync();
            await RefreshTransactionsAsync();
        }
    }

    [RelayCommand]
    private async Task AskAiAsync()
    {
        if (SelectedAsset == null) return;
        IsAiLoading = true;
        AiRecommendation = "";
        AiExplanation = "";

        try
        {
            var entity = await _db.Assets.FirstAsync(a => a.Id == SelectedAsset.Id);
            var closes = await _db.PriceHistories
                .Where(p => p.AssetId == entity.Id)
                .OrderByDescending(p => p.Timestamp)
                .Take(50)
                .Select(p => p.Close)
                .ToListAsync();
            closes.Reverse();

            var last5 = closes.TakeLast(5).ToList();
            var sma = _analysis.GetLatestSma(closes, 20);
            var ema = _analysis.GetLatestEma(closes, 12);
            var rsi = _analysis.GetLatestRsi(closes, 14);

            var (ok, rec, expl, err) = await _gemini.GetRecommendationAsync(entity, last5, sma, ema, rsi);
            RunOnUi(() =>
            {
                if (ok)
                {
                    AiRecommendation = rec;
                    AiExplanation = expl;
                    StatusMessage = "Рекомендацію ШІ отримано.";
                }
                else
                {
                    StatusMessage = err ?? "Помилка ШІ.";
                    Log.Warning("ШІ: {Err}", err);
                }
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Помилка запиту до ШІ");
            StatusMessage = ex.Message;
        }
        finally
        {
            RunOnUi(() => IsAiLoading = false);
        }
    }

    private async Task<bool> ValidateTradeAsync(string operation)
    {
        if (SelectedAsset == null) return false;

        var holding = await _db.Portfolios
            .Where(p => p.AssetId == SelectedAsset.Id)
            .Select(p => p.Quantity)
            .FirstOrDefaultAsync();

        var model = new TradeOrderModel
        {
            Operation = operation,
            Quantity = TradeQuantity,
            Price = SelectedAsset.CurrentPrice,
            Balance = Balance,
            HoldingQuantity = holding
        };

        var result = await _validator.ValidateAsync(model);
        if (!result.IsValid)
        {
            ValidationMessage = string.Join(" ", result.Errors.Select(e => e.ErrorMessage));
            Log.Warning("Помилка валідації: {Msg}", ValidationMessage);
            return false;
        }

        ValidationMessage = "";
        return true;
    }

    private async Task RefreshPortfolioAsync()
    {
        var rows = await _db.Portfolios
            .Include(p => p.Asset)
            .ToListAsync();

        RunOnUi(() =>
        {
            PortfolioItems.Clear();
            foreach (var p in rows)
            {
                var (pnl, pct) = TradeService.CalculateMetrics(p.Quantity, p.AverageBuyPrice, p.Asset.CurrentPrice);
                PortfolioItems.Add(new PortfolioItemViewModel
                {
                    Symbol = p.Asset.Symbol,
                    Name = p.Asset.Name,
                    Quantity = p.Quantity,
                    AverageBuyPrice = p.AverageBuyPrice,
                    MarketValue = p.Quantity * p.Asset.CurrentPrice,
                    UnrealizedPnL = pnl,
                    PnLPercent = pct,
                    IsPositive = pnl >= 0
                });
            }
        });
    }

    private async Task RefreshTransactionsAsync()
    {
        _allTransactions = await _db.Transactions
            .Include(t => t.Asset)
            .OrderByDescending(t => t.Timestamp)
            .Select(t => new TransactionItemViewModel
            {
                Id = t.Id,
                Symbol = t.Asset.Symbol,
                Type = t.Type,
                Price = t.Price,
                Quantity = t.Quantity,
                Timestamp = t.Timestamp,
                Profit = t.Profit
            })
            .ToListAsync();

        ApplyTransactionFilter();
    }

    private void ApplyTransactionFilter()
    {
        var query = _allTransactions.AsEnumerable();
        if (FilterSymbol != "Усі")
            query = query.Where(t => t.Symbol == FilterSymbol);
        if (FilterType != "Усі")
            query = query.Where(t => t.Type == FilterType);

        RunOnUi(() =>
        {
            FilteredTransactions.Clear();
            foreach (var t in query)
                FilteredTransactions.Add(t);
        });
    }

    private void RunOnUi(Action action)
    {
        if (_dispatcher.CheckAccess())
            action();
        else
            _dispatcher.Invoke(action);
    }
}
