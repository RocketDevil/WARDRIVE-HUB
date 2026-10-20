using System.Text.Json;

namespace WardriveHub.Services;

/// <summary>
/// Keeps the daily budget per account (bytes per UTC day).
///
/// The basis are the limits that the services set themselves:
///  - 10 MiB per file (on the wire and decompressed) - we stay at 9 MB
///  - 200 000 records per file - we take 180 000
///  - 256 MiB per account and UTC day - we stop at 240 MB
///
/// The counter lives in data\budget.json so that a restart does not reset
/// the budget.
/// </summary>
public sealed class BudgetTracker
{
    private readonly object _lock = new();
    private readonly string _path;
    private Dictionary<string, Dictionary<string, long>> _data = new();

    public BudgetTracker()
    {
        AppPaths.EnsureAll();
        _path = Path.Combine(AppPaths.Data, "budget.json");
        Load();
    }

    private static string Today() => DateTime.UtcNow.ToString("yyyy-MM-dd");

    public long Used(string scope, string day = "")
    {
        lock (_lock)
        {
            if (!_data.TryGetValue(day.Length > 0 ? day : Today(), out var scopes)) return 0;
            return scopes.TryGetValue(scope, out var v) ? v : 0;
        }
    }

    public long LimitBytes(int budgetMb) => (long)Math.Max(1, budgetMb) * 1024 * 1024;

    /// <summary>Does the upload still fit into the daily budget?</summary>
    public bool Fits(string scope, long bytes, int budgetMb, out long used)
    {
        used = Used(scope);
        var limit = LimitBytes(budgetMb);
        return used + bytes <= limit;
    }

    public void Add(string scope, long bytes)
    {
        if (bytes <= 0) return;
        lock (_lock)
        {
            var day = Today();
            if (!_data.TryGetValue(day, out var scopes))
            {
                scopes = new Dictionary<string, long>();
                _data[day] = scopes;
            }
            scopes[scope] = scopes.GetValueOrDefault(scope) + bytes;

            // do not keep older days
            var keep = new List<string> { day };
            foreach (var k in _data.Keys.ToList())
                if (k != day && _data[k].Values.Sum() == 0) keep.Add(k);
            foreach (var k in _data.Keys.ToList())
                if (!keep.Contains(k)) _data.Remove(k);

            Save();
        }
    }

    public void Reset(string? scope = null)
    {
        lock (_lock)
        {
            if (scope is null) _data.Clear();
            else if (_data.TryGetValue(Today(), out var scopes)) scopes.Remove(scope);
            Save();
        }
    }

    /// <summary>Bytes per account for today (as text for the UI).</summary>
    public Dictionary<string, long> TodayScopes()
    {
        lock (_lock)
        {
            return _data.TryGetValue(Today(), out var scopes)
                ? new Dictionary<string, long>(scopes)
                : new Dictionary<string, long>();
        }
    }

    private void Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var json = File.ReadAllText(_path);
                _data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, long>>>(json)
                        ?? new Dictionary<string, Dictionary<string, long>>();
            }
        }
        catch { _data = new Dictionary<string, Dictionary<string, long>>(); }
    }

    private void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_path, json);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("budget write failed: " + ex.Message);
        }
    }
}
