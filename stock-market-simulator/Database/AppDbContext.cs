using Microsoft.EntityFrameworkCore;
using stock_market_simulator.Models;

namespace stock_market_simulator.Database;

public class AppDbContext : DbContext
{
    public AppDbContext() { }

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<PriceHistory> PriceHistories => Set<PriceHistory>();
    public DbSet<Portfolio> Portfolios => Set<Portfolio>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<AiRecommendation> AiRecommendations => Set<AiRecommendation>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseSqlite("Data Source=trading_simulator.db");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Asset>(e =>
        {
            e.HasIndex(a => a.Symbol).IsUnique();
            e.Property(a => a.CurrentPrice).HasPrecision(18, 8);
            e.Property(a => a.MarketCap).HasPrecision(18, 2);
        });

        modelBuilder.Entity<PriceHistory>(e =>
        {
            e.Property(p => p.Open).HasPrecision(18, 8);
            e.Property(p => p.High).HasPrecision(18, 8);
            e.Property(p => p.Low).HasPrecision(18, 8);
            e.Property(p => p.Close).HasPrecision(18, 8);
            e.Property(p => p.Volume).HasPrecision(18, 2);
            e.HasOne(p => p.Asset).WithMany(a => a.PriceHistories).HasForeignKey(p => p.AssetId);
        });

        modelBuilder.Entity<Portfolio>(e =>
        {
            e.Property(p => p.Quantity).HasPrecision(18, 8);
            e.Property(p => p.AverageBuyPrice).HasPrecision(18, 8);
            e.Property(p => p.TotalInvested).HasPrecision(18, 2);
            e.HasOne(p => p.Asset).WithMany(a => a.Portfolios).HasForeignKey(p => p.AssetId);
        });

        modelBuilder.Entity<Transaction>(e =>
        {
            e.Property(t => t.Price).HasPrecision(18, 8);
            e.Property(t => t.Quantity).HasPrecision(18, 8);
            e.Property(t => t.Profit).HasPrecision(18, 2);
            e.HasOne(t => t.Asset).WithMany(a => a.Transactions).HasForeignKey(t => t.AssetId);
        });

        modelBuilder.Entity<AiRecommendation>(e =>
        {
            e.HasOne(a => a.Asset).WithMany(x => x.AiRecommendations).HasForeignKey(a => a.AssetId);
        });
    }
}
