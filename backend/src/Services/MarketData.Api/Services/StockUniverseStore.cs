using System.Text.Json;
using TradeTicker.Contracts.Models;

namespace MarketData.Api.Services;

public sealed class StockUniverseStore
{
    private readonly string _storagePath;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, NiftyStockDefinition> _baseBySymbol;
    private readonly Dictionary<string, NiftyStockDefinition> _customBySymbol;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public StockUniverseStore(IHostEnvironment environment)
    {
        _storagePath = Path.Combine(environment.ContentRootPath, "custom-stocks.json");
        _baseBySymbol = Nifty100Universe.Stocks.ToDictionary(s => s.Symbol, StringComparer.OrdinalIgnoreCase);
        _customBySymbol = new Dictionary<string, NiftyStockDefinition>(StringComparer.OrdinalIgnoreCase);
        LoadFromDisk();
    }

    public IReadOnlyList<NiftyStockDefinition> GetAll()
    {
        lock (_lock)
        {
            return [.. Nifty100Universe.Stocks, .. _customBySymbol.Values.OrderBy(s => s.Symbol)];
        }
    }

    public NiftyStockDefinition? Find(string symbol)
    {
        if (_baseBySymbol.TryGetValue(symbol, out var baseStock))
        {
            return baseStock;
        }

        lock (_lock)
        {
            return _customBySymbol.TryGetValue(symbol, out var customStock) ? customStock : null;
        }
    }

    public bool IsBaseNifty100(string symbol) => _baseBySymbol.ContainsKey(symbol);

    public NiftyStockDefinition UpsertCustom(string symbol, string companyName, string sector)
    {
        var normalized = symbol.Trim().ToUpperInvariant();
        var item = new NiftyStockDefinition(
            normalized,
            string.IsNullOrWhiteSpace(companyName) ? normalized : companyName.Trim(),
            string.IsNullOrWhiteSpace(sector) ? "Custom Watchlist" : sector.Trim(),
            IsCustom: true);

        lock (_lock)
        {
            _customBySymbol[normalized] = item;
            SaveToDiskLocked();
        }

        return item;
    }

    public bool RemoveCustom(string symbol)
    {
        lock (_lock)
        {
            if (!_customBySymbol.Remove(symbol.Trim()))
            {
                return false;
            }

            SaveToDiskLocked();
            return true;
        }
    }

    private void LoadFromDisk()
    {
        if (!File.Exists(_storagePath))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(_storagePath);
            var items = JsonSerializer.Deserialize<List<NiftyStockDefinition>>(json, JsonOptions);
            if (items is null) return;

            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.Symbol) && !_baseBySymbol.ContainsKey(item.Symbol))
                {
                    _customBySymbol[item.Symbol] = item with { IsCustom = true };
                }
            }
        }
        catch
        {
            // Ignore corrupted custom-stocks.json on startup
        }
    }

    private void SaveToDiskLocked()
    {
        var json = JsonSerializer.Serialize(_customBySymbol.Values.OrderBy(s => s.Symbol).ToList(), JsonOptions);
        File.WriteAllText(_storagePath, json);
    }
}
