using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Haelt den letzten Scan je Datenart (Flugzeuge, Mesh-Knoten) im Speicher
/// und auf der Platte, damit die Karte sie auch nach einem Neustart zeigt.
/// </summary>
public sealed class LiveState
{
    private readonly SettingsStore _settings;
    private readonly object _lock = new();

    public List<AircraftRecord> Aircraft { get; private set; } = new();
    public List<MeshNode> Nodes { get; private set; } = new();
    public DateTimeOffset? AircraftAt { get; private set; }
    public DateTimeOffset? NodesAt { get; private set; }
    public string AircraftSource { get; private set; } = "";
    public string NodesSource { get; private set; } = "";
    public string LastError { get; private set; } = "";

    public LiveState(SettingsStore settings)
    {
        _settings = settings;
        Load();
    }

    private string AircraftFile => Path.Combine(AppPaths.Data, "aircraft.json");
    private string NodesFile => Path.Combine(AppPaths.Data, "mesh.json");

    public void SetAircraft(List<AircraftRecord> list, string source)
    {
        lock (_lock)
        {
            Aircraft = list;
            AircraftAt = DateTimeOffset.Now;
            AircraftSource = source;
        }
        TrySave(AircraftFile, list);
    }

    public void SetNodes(List<MeshNode> list, string source)
    {
        lock (_lock)
        {
            Nodes = list;
            NodesAt = DateTimeOffset.Now;
            NodesSource = source;
        }
        TrySave(NodesFile, list);
    }

    public (List<AircraftRecord> List, DateTimeOffset? At) GetAircraft()
    {
        lock (_lock) return (Aircraft.ToList(), AircraftAt);
    }

    public (List<MeshNode> List, DateTimeOffset? At) GetNodes()
    {
        lock (_lock) return (Nodes.ToList(), NodesAt);
    }

    // ------------------------------------------------------------- Scans

    /// <summary>Liest die konfigurierte ADS-B-Quelle ein.</summary>
    public ScanResult ScanAdsb()
    {
        var cfg = _settings.Get().Adsb;
        var res = new ScanResult { Source = cfg.Source };

        string? text = null;
        switch (cfg.Source.ToLowerInvariant())
        {
            case "file":
                text = SourceReader.ReadFile(cfg.File);
                res.Source = cfg.File;
                break;
            case "serial":
                text = SourceReader.ReadSerial(cfg.Port, cfg.Baud, 10);
                res.Source = $"{cfg.Port} @{cfg.Baud}";
                break;
            default:
                text = SourceReader.ReadUrlAsync(cfg.Url).GetAwaiter().GetResult();
                res.Source = cfg.Url;
                break;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            res.Note = "Keine Daten von der Quelle - Pfad/URL/Port pruefen";
            LastError = res.Note;
            return res;
        }

        List<AircraftRecord> list;
        try
        {
            var trimmed = text.TrimStart();
            list = AdsbParser.ParseAny(text);
        }
        catch (Exception ex)
        {
            res.Note = "Parse-Fehler: " + ex.Message;
            LastError = res.Note;
            return res;
        }

        list = FilterPlausible(list, cfg.HomeLat, cfg.HomeLon);

        res.Count = list.Count;
        res.WithPosition = list.Count(a => a.HasPosition);
        res.Aircraft = list;
        res.Note = $"{list.Count} Flugzeuge, davon {res.WithPosition} mit Position";

        SetAircraft(list, res.Source);
        LastError = "";
        return res;
    }

    /// <summary>Liest die konfigurierte Mesh-Quelle ein.</summary>
    public ScanResult ScanMesh()
    {
        var cfg = _settings.Get().Mesh;
        var res = new ScanResult { Source = cfg.Source };

        string? text = null;
        switch (cfg.Source.ToLowerInvariant())
        {
            case "file":
                text = SourceReader.ReadFile(cfg.File);
                res.Source = cfg.File;
                break;
            case "serial":
                text = SourceReader.ReadSerial(cfg.Port, cfg.Baud, 10);
                res.Source = $"{cfg.Port} @{cfg.Baud}";
                break;
            default:
                text = SourceReader.ReadUrlAsync(cfg.Url).GetAwaiter().GetResult();
                res.Source = cfg.Url;
                break;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            res.Note = "Keine Daten von der Quelle - Pfad/URL/Port pruefen";
            LastError = res.Note;
            return res;
        }

        List<MeshNode> list;
        try
        {
            var trimmed = text.TrimStart();
            list = trimmed.StartsWith("{") || trimmed.StartsWith("[")
                ? MeshParser.ParseJson(text)
                : MeshParser.ParseText(text, cfg.Protocol);
        }
        catch (Exception ex)
        {
            res.Note = "Parse-Fehler: " + ex.Message;
            LastError = res.Note;
            return res;
        }

        res.Count = list.Count;
        res.WithPosition = list.Count(n => n.HasPosition);
        res.Nodes = list;
        res.Note = $"{list.Count} Knoten, davon {res.WithPosition} mit Position";

        SetNodes(list, res.Source);
        LastError = "";
        return res;
    }

    /// <summary>
    /// Liest mehrere Dateien auf einmal ein und fuegt sie zu einer Quelle
    /// zusammen (z.B. mehrere tar1090-History-Chunks oder mehrere
    /// dump1090-Snapshots zu einem Flugzeug-Satz).
    /// </summary>
    public ScanResult LoadFiles(DataKind kind, IEnumerable<(string Name, string Text)> files)
    {
        var res = new ScanResult { Source = "Datei-Upload" };
        var list = files.ToList();
        if (list.Count == 0)
        {
            res.Note = "Keine Datei ausgewaehlt";
            return res;
        }

        try
        {
            if (kind == DataKind.Adsb)
            {
                var all = new List<AircraftRecord>();
                foreach (var f in list) all.AddRange(AdsbParser.ParseAny(f.Text));

                // je ICAO der beste Datensatz: Position gewinnt, dann der juengste
                var merged = new Dictionary<string, AircraftRecord>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in all)
                {
                    if (!merged.TryGetValue(a.Icao, out var cur)) { merged[a.Icao] = a; continue; }
                    merged[a.Icao] = Better(cur, a);
                }

                var result = merged.Values.OrderBy(a => a.Icao).ToList();
                res.Count = result.Count;
                res.WithPosition = result.Count(a => a.HasPosition);
                res.Aircraft = result;
                res.Note = $"{list.Count} Datei(en) -> {result.Count} Flugzeuge, davon {res.WithPosition} mit Position";
                SetAircraft(result, res.Source);
            }
            else
            {
                var all = new List<MeshNode>();
                foreach (var f in list) all.AddRange(MeshParser.ParseJson(f.Text));

                var merged = new Dictionary<string, MeshNode>(StringComparer.OrdinalIgnoreCase);
                foreach (var n in all)
                {
                    var key = string.IsNullOrEmpty(n.NodeId) ? n.Name : n.NodeId;
                    if (key.Length == 0) continue;
                    if (!merged.TryGetValue(key, out var cur)) { merged[key] = n; continue; }
                    // Position und Name vom besseren Datensatz uebernehmen
                    if (n.HasPosition && !cur.HasPosition) { n.Name = cur.Name.Length > 0 ? cur.Name : n.Name; merged[key] = n; }
                    else if (n.HasPosition && cur.HasPosition && (n.FirstSeen ?? DateTimeOffset.MinValue) > (cur.FirstSeen ?? DateTimeOffset.MinValue))
                        merged[key] = n;
                }

                var result = merged.Values.ToList();
                res.Count = result.Count;
                res.WithPosition = result.Count(n => n.HasPosition);
                res.Nodes = result;
                res.Note = $"{list.Count} Datei(en) -> {result.Count} Knoten, davon {res.WithPosition} mit Position";
                SetNodes(result, res.Source);
            }
        }
        catch (Exception ex)
        {
            res.Note = "Parse-Fehler: " + ex.Message;
            LastError = res.Note;
            return res;
        }

        LastError = "";
        return res;
    }

    private static AircraftRecord Better(AircraftRecord a, AircraftRecord b)
    {
        if (b.HasPosition && !a.HasPosition) return b;
        if (a.HasPosition && !b.HasPosition) return a;
        return (b.Observed ?? DateTimeOffset.MinValue) > (a.Observed ?? DateTimeOffset.MinValue) ? b : a;
    }

    /// <summary>
    /// Sorgt fuer aktuelle Daten: ist der letzte Scan aelter als
    /// <paramref name="maxAgeSeconds"/>, wird neu gelesen.
    /// </summary>
    public void EnsureFresh(DataKind kind, int maxAgeSeconds = 60)
    {
        if (kind == DataKind.Adsb)
        {
            var (_, at) = GetAircraft();
            if (at is null || (DateTimeOffset.Now - at.Value).TotalSeconds > maxAgeSeconds)
                ScanAdsb();
        }
        else if (kind == DataKind.Mesh)
        {
            var (_, at) = GetNodes();
            if (at is null || (DateTimeOffset.Now - at.Value).TotalSeconds > maxAgeSeconds)
                ScanMesh();
        }
    }

    /// <summary>
    /// Verwirft Positionen, die weit vom Median entfernt sind - sonst lehnt
    /// WDGWars den ganzen Batch ("Geographic span too large") ab.
    /// </summary>
    public static List<AircraftRecord> FilterPlausible(List<AircraftRecord> items, double? homeLat, double? homeLon, double maxKm = 500)
    {
        var withPos = items.Where(a => a.HasPosition).ToList();
        if (withPos.Count < 3) return items;

        double refLat, refLon;
        if (homeLat.HasValue && homeLon.HasValue)
        {
            refLat = homeLat.Value; refLon = homeLon.Value;
        }
        else
        {
            refLat = Median(withPos.Select(a => a.Lat!.Value));
            refLon = Median(withPos.Select(a => a.Lon!.Value));
        }

        var kept = new List<AircraftRecord>();
        foreach (var a in items)
        {
            if (!a.HasPosition) { kept.Add(a); continue; }
            if (DistanceKm(a.Lat!.Value, a.Lon!.Value, refLat, refLon) <= maxKm) kept.Add(a);
        }
        return kept;
    }

    private static double Median(IEnumerable<double> xs)
    {
        var arr = xs.OrderBy(x => x).ToArray();
        if (arr.Length == 0) return 0;
        return arr.Length % 2 == 1 ? arr[arr.Length / 2] : (arr[arr.Length / 2 - 1] + arr[arr.Length / 2]) / 2;
    }

    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371.0;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * r * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    // ------------------------------------------------------------- Persistenz

    private void TrySave(string path, object data)
    {
        try
        {
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = false });
            File.WriteAllText(path, json);
        }
        catch { }
    }

    private void Load()
    {
        try
        {
            if (File.Exists(AircraftFile))
            {
                var list = JsonSerializer.Deserialize<List<AircraftRecord>>(File.ReadAllText(AircraftFile));
                if (list is not null) { Aircraft = list; AircraftAt = DateTimeOffset.Now; }
            }
            if (File.Exists(NodesFile))
            {
                var list = JsonSerializer.Deserialize<List<MeshNode>>(File.ReadAllText(NodesFile));
                if (list is not null) { Nodes = list; NodesAt = DateTimeOffset.Now; }
            }
        }
        catch { }
    }
}
