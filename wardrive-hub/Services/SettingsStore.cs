using System.Text.Json;
using System.Text.Json.Serialization;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Persistiert die Einstellungen in data\config.json.
/// Secrets (Tokens, Keys) werden nie an den Browser zurueckgegeben.
/// </summary>
public class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly object _lock = new();
    private AppSettings _settings;

    public SettingsStore()
    {
        AppPaths.EnsureAll();
        _settings = new AppSettings();
        Load();
        EnsureDefaults();
    }

    /// <summary>Beim ersten Start den bekannten CSV-Ordner vorschlagen.</summary>
    private void EnsureDefaults()
    {
        if (_settings.CsvFolders.Length > 0) return;
        const string known = @"J:\PURE WARDRIVER\Wigle CVS SAFES";
        if (Directory.Exists(known))
        {
            _settings.CsvFolders = new[] { known };
            Persist();
        }
    }

    public AppSettings Get()
    {
        lock (_lock) return Clone(_settings);
    }

    /// <summary>Raw-Werte inkl. Secrets (nur serverseitig verwenden).</summary>
    public (AppSettings Settings, string? Secret) GetWithSecret(string targetId, string key)
    {
        lock (_lock)
        {
            if (_settings.Targets.TryGetValue(targetId, out var t) &&
                t.Values.TryGetValue(key, out var v))
                return (Clone(_settings), v);
            return (Clone(_settings), null);
        }
    }

    public string? GetSecret(string targetId, string key)
    {
        lock (_lock)
        {
            if (_settings.Targets.TryGetValue(targetId, out var t) &&
                t.Values.TryGetValue(key, out var v))
                return v;
            return null;
        }
    }

    public string? GetOption(string targetId, string key, string fallback = "")
    {
        lock (_lock)
        {
            if (_settings.Targets.TryGetValue(targetId, out var t) &&
                t.Options.TryGetValue(key, out var v))
                return v;
            return fallback;
        }
    }

    public bool IsEnabled(string targetId)
    {
        lock (_lock)
        {
            if (_settings.Targets.TryGetValue(targetId, out var t))
                return t.Enabled;
            return true;
        }
    }

    /// <summary>
    /// Speichert die Einstellungen. Secrets werden nur ueberschrieben, wenn ein
    /// neuer Wert mitgeschickt wird (leerer Wert = unveraendert).
    /// </summary>
    public AppSettings Save(AppSettings incoming, Dictionary<string, Dictionary<string, string>>? newSecrets = null,
        HashSet<string>? clearedSecrets = null)
    {
        lock (_lock)
        {
            _settings.CsvFolders = (incoming.CsvFolders ?? Array.Empty<string>())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim().TrimEnd('\\'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            _settings.DeleteCsvAfterImport = incoming.DeleteCsvAfterImport;
            _settings.AutoImportOnStart = incoming.AutoImportOnStart;
            _settings.DeleteCsvAfterUpload = incoming.DeleteCsvAfterUpload;
            _settings.ConvertInBackground = incoming.ConvertInBackground;
            _settings.Map = incoming.Map ?? new MapSettings();
            _settings.UpdateUrl = incoming.UpdateUrl ?? _settings.UpdateUrl;
            _settings.Adsb = incoming.Adsb ?? new AdsbSettings();
            _settings.Mesh = incoming.Mesh ?? new MeshSettings();
            _settings.Favorites = incoming.Favorites ?? new List<UploadFavorite>();

            foreach (var (id, t) in incoming.Targets ?? new Dictionary<string, TargetSettings>())
            {
                if (!_settings.Targets.TryGetValue(id, out var existing))
                {
                    existing = new TargetSettings();
                    _settings.Targets[id] = existing;
                }
                existing.Enabled = t.Enabled;

                foreach (var (k, v) in t.Options ?? new Dictionary<string, string>())
                    existing.Options[k] = v;

                foreach (var (k, v) in t.Values ?? new Dictionary<string, string>())
                {
                    // Secret-Felder nur bei gesendeten Werten ueberschreiben.
                    if (string.IsNullOrEmpty(v)) continue;
                    existing.Values[k] = v;
                }
            }

            if (newSecrets is not null)
            {
                foreach (var (id, kv) in newSecrets)
                {
                    if (!_settings.Targets.TryGetValue(id, out var existing))
                    {
                        existing = new TargetSettings();
                        _settings.Targets[id] = existing;
                    }
                    foreach (var (k, v) in kv)
                        existing.Values[k] = v;
                }
            }

            if (clearedSecrets is not null)
            {
                foreach (var path in clearedSecrets)
                {
                    var parts = path.Split('.', 2);
                    if (parts.Length != 2) continue;
                    if (_settings.Targets.TryGetValue(parts[0], out var t))
                        t.Values.Remove(parts[1]);
                }
            }

            Persist();
            return Clone(_settings);
        }
    }

    public void SetUploadState(string targetId, string state)
    {
        lock (_lock)
        {
            if (!_settings.Targets.TryGetValue(targetId, out var t))
            {
                t = new TargetSettings();
                _settings.Targets[targetId] = t;
            }
            t.Options["lastUpload"] = state;
            Persist();
        }
    }

    private void Load()
    {
        if (!File.Exists(AppPaths.ConfigFile))
            return;
        try
        {
            var json = File.ReadAllText(AppPaths.ConfigFile);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);
            if (loaded is not null) _settings = loaded;
        }
        catch (Exception)
        {
            // Beschaedigte Config -> Defaults, nicht crashen.
        }
    }

    private void Persist()
    {
        try
        {
            var json = JsonSerializer.Serialize(_settings, JsonOpts);
            var tmp = AppPaths.ConfigFile + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, AppPaths.ConfigFile, overwrite: true);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("config write failed: " + ex.Message);
        }
    }

    private static AppSettings Clone(AppSettings s) =>
        JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(s, JsonOpts), JsonOpts)!;
}
