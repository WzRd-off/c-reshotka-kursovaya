using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using stock_market_simulator.Database;
using stock_market_simulator.Services;
using stock_market_simulator.ViewModels;

namespace stock_market_simulator;

public partial class App : Application
{
    private ServiceProvider? _services;
    private MarketSimulatorService? _simulator;

    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        Directory.CreateDirectory("logs");
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File("logs/app_log.txt", rollingInterval: RollingInterval.Day)
            .WriteTo.Console()
            .CreateLogger();

        Log.Information("Запуск симулятора торгівлі");

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var apiKey = configuration["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");

        var services = new ServiceCollection();
        services.AddSingleton<AppDbContext>(_ =>
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=trading_simulator.db").Options;
            return new AppDbContext(options);
        });
        services.AddSingleton<AppStateService>();
        services.AddSingleton<TechnicalAnalysisService>();
        services.AddSingleton<MarketSimulatorService>();
        services.AddSingleton<TradeService>();
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(60) });
        services.AddSingleton(sp => new GeminiAiService(
            sp.GetRequiredService<HttpClient>(),
            sp.GetRequiredService<AppDbContext>(),
            apiKey));
        services.AddSingleton<MainViewModel>();

        _services = services.BuildServiceProvider();

        var db = _services.GetRequiredService<AppDbContext>();
        await DbInitializer.InitializeAsync(db);

        var vm = _services.GetRequiredService<MainViewModel>();
        await vm.InitializeAsync();

        _simulator = _services.GetRequiredService<MarketSimulatorService>();
        _simulator.Start();

        new MainWindow { DataContext = vm }.Show();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_simulator != null)
            await _simulator.DisposeAsync();
        _services?.Dispose();
        Log.Information("Завершення роботи додатку");
        await Log.CloseAndFlushAsync();
        base.OnExit(e);
    }
}
