using System.Text.Json;

namespace WardriveHub.Services;

/// <summary>
/// Remembers what was already sent to which target.
///
/// Wardrift only counts an aircraft once per UTC observation day -
/// sending it again on the same day brings nothing extra. The same
/// applies to the other targets that count duplicate records.
/// </summary>
public sealed class SentRegistry
{
    private readonly object _lock = new();
    private readonly string _path;
    private Dictionary<string, Dictionary<string, string>> _data = new();

    public SentRegistry()
    {
        AppPaths.EnsureAll();
        _path = Path.Combine(AppPaths.Data, "sent.json");
        Load();
    }

    public static string Day(DateTimeOffset? when = null) =>
        (when ?? DateTimeOffset.UtcNow).ToString("yyyy-MM-dd");

    public bool AlreadySent(string target, string key, string day)
    {
        if (string.IsNullOrEmpty(key)) return false;
        lock (_lock)
        {
            return _data.TryGetValue(target, out var keys) &&
                   keys.TryGetValue(key, out var d) && d == day;
        }
    }

    public void MarkSent(string target, string key, string day)
    {
        if (string.IsNullOrEmpty(key)) return;
        lock (_lock)
        {
            if (!_data.TryGetValue(target, out var keys))
            {
                keys = new Dictionary<string, string>();
                _data[target] = keys;
            }
            keys[key] = day;

            // only keep the last 7 days
            var keep = DateTime.UtcNow.AddDays(-7).ToString("yyyy-MM-dd");
            foreach (var k in keys.Where(x => string.CompareOrdinal(x.Value, keep) < 0).Select(x => x.Key).ToList())
                keys.Remove(k);
        }
        Save();
    }

    public int Count(string target)
    {
        lock (_lock) return _data.TryGetValue(target, out var keys) ? keys.Count : 0;
    }

    /// <summary>Number of records already sent today per target.</summary>
    public Dictionary<string, int> Counts(string? day = null)
    {
        var d = day ?? Day();
        lock (_lock)
        {
            var res = new Dictionary<string, int>();
            foreach (var (target, keys) in _data)
            {
                var n = keys.Count(kv => kv.Value == d);
                if (n > 0) res[target] = n;
            }
            return res;
        }
    }

    public void Reset(string? target = null)
    {
        lock (_lock)
        {
            if (target is null) _data.Clear();
            else _data.Remove(target);
        }
        Save();
    }

    private void Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var json = File.ReadAllText(_path);
                _data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json)
                        ?? new Dictionary<string, Dictionary<string, string>>();
            }
        }
        catch { _data = new Dictionary<string, Dictionary<string, string>>(); }
    }

    private void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_path, json);
        }
        catch { }
    }
}
