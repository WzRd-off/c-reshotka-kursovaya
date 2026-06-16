namespace stock_market_simulator.Services;

public sealed class AppStateService
{
    private readonly object _lock = new();
    private decimal _balance = 10_000m;

    public decimal Balance
    {
        get { lock (_lock) return _balance; }
    }

    public event Action<decimal>? BalanceChanged;

    public bool TryDebit(decimal amount)
    {
        lock (_lock)
        {
            if (amount > _balance)
                return false;
            _balance -= amount;
            BalanceChanged?.Invoke(_balance);
            return true;
        }
    }

    public void Credit(decimal amount)
    {
        lock (_lock)
        {
            _balance += amount;
            BalanceChanged?.Invoke(_balance);
        }
    }
}
