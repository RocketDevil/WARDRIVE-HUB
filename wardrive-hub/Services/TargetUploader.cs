using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WardriveHub.Services;

using WardriveHub.Models;

public sealed class UploadOutcome
{
    public bool Ok { get; set; }
    public string Message { get; set; } = "";
    public int Files { get; set; }
    public long Bytes { get; set; }
    public int Rows { get; set; }
    public int Exp { get; set; }
}

/// <summary>Result of a credential test.</summary>
public sealed class TargetTestResult
{
    public bool Ok { get; set; }
    public string Message { get; set; } = "";
}

/// <summary>
/// Sends a track to a target. The background converter builds the
/// matching payload beforehand (Wigle 1.6, cell CSV or JSON).
/// </summary>
public sealed class TargetUploader
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All
    })
    {
        Timeout = TimeSpan.FromMinutes(15)
    };

    private readonly SettingsStore _store;
    private readonly TrackStore _tracks;
    private readonly LiveState _live;
    private readonly SentRegistry _sent;

    public TargetUploader(SettingsStore store, TrackStore tracks, LiveState live, SentRegistry sent)
    {
        _store = store;
        _tracks = tracks;
        _live = live;
        _sent = sent;
    }

    // ------------------------------------------------------------- Limits

    /// <summary>Maximum file size in bytes (default 9 MB, service limit 10 MiB).</summary>
    public int MaxFileBytes(TargetSpec spec)
    {
        var mb = int.TryParse(_store.GetOption(spec.Scope, "maxFileMb", "9"), out var v) ? v : 9;
        return Math.Clamp(mb, 1, 64) * 1024 * 1024;
    }

    /// <summary>Maximum rows per file (default 180 000, service limit 200 000).</summary>
    public int MaxRows(TargetSpec spec)
    {
        var n = int.TryParse(_store.GetOption(spec.Scope, "maxRows", "180000"), out var v) ? v : 180_000;
        return Math.Clamp(n, 100, 200_000);
    }

    /// <summary>Daily budget in MB (default 240, service limit 256 MiB per UTC day).</summary>
    public int DayBudgetMb(TargetSpec spec)
    {
        var mb = int.TryParse(_store.GetOption(spec.Scope, "dayBudgetMb", "240"), out var v) ? v : 240;
        return Math.Clamp(mb, 1, 1024);
    }

    /// <summary>
    /// Only builds the payload (background converter), without sending it.
    /// The result is then in the converter cache and can be uploaded right away.
    /// </summary>
    public (int Files, long Bytes) Prepare(TargetSpec spec, TrackInfo track)
    {
        var parts = BuildPayload(spec, track);
        return (parts.Count, parts.Sum(p => (long)p.Data.Length));
    }

    public async Task<UploadOutcome> UploadAsync(TargetSpec spec, TrackInfo track,
        Action<string>? log = null, CancellationToken ct = default)
    {
        log?.Invoke($"[{spec.Name}] {track.Name}: Payload wird erzeugt ...");
        var payload = BuildPayload(spec, track);
        if (payload.Count == 0)
            return new UploadOutcome { Ok = false, Message = "Keine verwertbaren Daten (leer)" };

        var total = new UploadOutcome { Ok = true };
        var messages = new List<string>();

        foreach (var part in payload)
        {
            ct.ThrowIfCancellationRequested();
            log?.Invoke($"[{spec.Name}] {track.Name}: {part.Name} ({part.Data.Length / 1024} KB) wird gesendet ...");

            var res = await SendAsync(spec, part, track, log, ct);
            total.Files++;
            total.Bytes += part.Data.Length;
            total.Rows += part.Rows;
            total.Exp += res.Exp;

            if (!res.Ok)
            {
                total.Ok = false;
                messages.Add($"{part.Name}: {res.Message}");
                // On an error do not send the rest.
                break;
            }
            messages.Add($"{part.Name}: {res.Message}");
        }

        total.Message = string.Join(" | ", messages);
        return total;
    }

    // ------------------------------------------------------------- Payload

    private sealed record Part(string Name, byte[] Data, int Rows, string ContentType = "text/csv");

    /// <summary>
    /// Sends the current scan (aircraft or mesh nodes) to a target.
    /// It is used for the data kinds ADS-B and Mesh - there are no
    /// CSV tracks there, but a live scan of the source.
    /// </summary>
    /// <summary>Only builds the payload, without sending it (preview/conversion).</summary>
    public (int Files, long Bytes) PrepareSource(TargetSpec spec, DataKind kind)
    {
        var parts = BuildSourcePayload(spec, kind);
        return (parts.Count, parts.Sum(p => (long)p.Data.Length));
    }
    public async Task<UploadOutcome> UploadSourceAsync(TargetSpec spec, DataKind kind,
        Action<string>? log = null, CancellationToken ct = default)
    {
        log?.Invoke($"[{spec.Name}] Payload wird aus dem Scan erzeugt ...");
        var parts = BuildSourcePayload(spec, kind);
        if (parts.Count == 0)
            return new UploadOutcome { Ok = false, Message = "Keine Daten im Scan (Quelle leer?)" };

        var total = new UploadOutcome { Ok = true, Files = parts.Count };
        var messages = new List<string>();

        foreach (var part in parts)
        {
            ct.ThrowIfCancellationRequested();
            log?.Invoke($"[{spec.Name}] {part.Name} ({part.Data.Length / 1024} KB) wird gesendet ...");

            var res = await SendAsync(spec, part, null, log, ct);
            total.Files++;
            total.Bytes += part.Data.Length;
            total.Rows += part.Rows;
            total.Exp += res.Exp;
            if (!res.Ok) total.Ok = false;
            messages.Add($"{part.Name}: {res.Message}");
        }

        total.Message = string.Join(" | ", messages);
        return total;
    }

    private List<Part> BuildSourcePayload(TargetSpec spec, DataKind kind)
    {
        var parts = new List<Part>();

        // dump1090-style JSON as a file (web form / Wardrift file path)
        if (spec.Format == PayloadFormat.Dump1090Json)
        {
            var (list, _) = _live.GetAircraft();
            if (list.Count == 0) return parts;
            var maxBytes = MaxFileBytes(spec);
            var maxRows = MaxRows(spec);

            var chunk = list.Take(maxRows).ToList();
            var partNo = 1;
            while (chunk.Count > 0)
            {
                var json = PayloadWriter.WriteDump1090Fa(chunk);
                var data = Encoding.UTF8.GetBytes(json);
                if (data.Length <= maxBytes || chunk.Count == 1)
                {
                    parts.Add(new Part($"aircraft-p{partNo}.json", data, chunk.Count, "application/json"));
                    break;
                }
                // too big -> halve the part
                chunk = chunk.Take(Math.Max(1, chunk.Count / 2)).ToList();
            }
            return parts;
        }

        if (spec.Format == PayloadFormat.WdgwarsEnvelope || spec.Id == TargetRegistry.Local)
        {
            var key = _store.GetSecret(spec.Scope, "apiKey") ?? "";
            object[] aircraft = Array.Empty<object>();
            object[] nodes = Array.Empty<object>();

            if (kind == DataKind.Adsb)
            {
                var (list, _) = _live.GetAircraft();
                aircraft = list.Where(a => a.HasPosition && a.Icao.Length == 6)
                    .Select(a => (object)new Dictionary<string, object?>
                    {
                        ["icao"] = a.Icao.ToUpperInvariant(),
                        ["callsign"] = a.Callsign,
                        ["lat"] = Math.Round(a.Lat!.Value, 6),
                        ["lon"] = Math.Round(a.Lon!.Value, 6),
                        ["alt_ft"] = a.AltFt ?? 0,
                        ["speed_kt"] = a.SpeedKt ?? 0,
                        ["heading"] = a.Heading ?? 0,
                        ["first_seen"] = (a.Observed ?? DateTimeOffset.UtcNow)
                            .ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                        ["type"] = "ADSB"
                    }).ToArray();
            }
            else if (kind == DataKind.Mesh)
            {
                var (list, _) = _live.GetNodes();
                nodes = list.Where(n => n.HasPosition && n.NodeId.Length >= 8)
                    .Select(n =>
                    {
                        var d = new Dictionary<string, object?>
                        {
                            ["node_id"] = n.NodeId.ToLowerInvariant(),
                            ["node_type"] = n.NodeType,
                            ["name"] = n.Name,
                            ["lat"] = Math.Round(n.Lat!.Value, 6),
                            ["lon"] = Math.Round(n.Lon!.Value, 6),
                            ["rssi"] = n.Rssi,
                            ["first_seen"] = (n.FirstSeen ?? DateTimeOffset.UtcNow)
                                .ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                            ["type"] = "MESHCORE",
                            ["network"] = n.Network
                        };
                        if (!string.IsNullOrEmpty(n.PublicKey)) d["public_key"] = n.PublicKey;
                        return (object)d;
                    }).ToArray();
            }

            if (aircraft.Length == 0 && nodes.Length == 0) return parts;

            var payload = new Dictionary<string, object?>
            {
                ["networks"] = Array.Empty<object>(),
                ["aircraft"] = aircraft,
                ["meshcore_nodes"] = nodes
            };

            // The local test server shows the payload unsigned - good for inspecting.
            if (spec.Id == TargetRegistry.Local)
            {
                var raw = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
                parts.Add(new Part($"{kind.Label().ToLowerInvariant()}-payload.json",
                    Encoding.UTF8.GetBytes(raw), aircraft.Length + nodes.Length, "application/json"));
                return parts;
            }

            if (string.IsNullOrWhiteSpace(key)) return parts;

            // Muninn chunks the aircraft into blocks (400 per request, 1 s pause),
            // so the 15 MB body cap is not exceeded.
            var maxRows = spec.MaxRowsPerRequest > 0 ? spec.MaxRowsPerRequest : 400;
            var chunkList = aircraft.ToList();
            if (chunkList.Count == 0) chunkList = nodes.ToList();

            var chunkSize = maxRows;
            var partNo = 1;
            var offset = 0;
            while (offset < chunkList.Count || partNo == 1)
            {
                var take = chunkList.Skip(offset).Take(chunkSize).ToArray();
                var subPayload = new Dictionary<string, object?>
                {
                    ["networks"] = Array.Empty<object>(),
                    ["aircraft"] = aircraft.Length > 0 ? take : Array.Empty<object>(),
                    ["meshcore_nodes"] = nodes.Length > 0 ? take : Array.Empty<object>()
                };

                var envelope = BuildEnvelope(key, subPayload);
                parts.Add(new Part($"{kind.Label().ToLowerInvariant()}-p{partNo}.json",
                    Encoding.UTF8.GetBytes(envelope), take.Length, "application/json"));

                offset += chunkSize;
                partNo++;
                if (chunkList.Count == 0) break;
            }
            return parts;
        }

        if (spec.Format == PayloadFormat.AdsbWardrift)
        {
            var (list, _) = _live.GetAircraft();
            var maxBytes = MaxFileBytes(spec);
            // RocketGod sends 5000 aircraft per file - far below the limits.
            var maxRows = Math.Min(5000, MaxRows(spec));

            // Already sent today? Wardrift only accepts it once
            // per UTC observation day.
            var fresh = list.Where(a => a.HasPosition).Where(a =>
                !_sent.AlreadySent(spec.Id, a.Icao.ToUpperInvariant(), SentRegistry.Day(a.Observed))).ToList();

            var chunk = fresh.Take(maxRows).ToList();
            var partNo = 1;
            while (chunk.Count > 0)
            {
                var records = chunk.Select(a => (object)new Dictionary<string, object?>
                {
                    ["hex"] = a.Icao.ToLowerInvariant(),
                    ["flight"] = a.Callsign,
                    ["lat"] = a.Lat,
                    ["lon"] = a.Lon,
                    ["alt_baro"] = a.AltFt ?? 0,
                    ["gs"] = a.SpeedKt ?? 0,
                    ["track"] = a.Heading ?? 0,
                    ["squawk"] = a.Squawk,
                    ["seen"] = Math.Round((DateTimeOffset.UtcNow - (a.Observed ?? DateTimeOffset.UtcNow)).TotalSeconds, 1),
                    ["seen_pos"] = 0
                }).ToList();

                var body = JsonSerializer.Serialize(new Dictionary<string, object?>
                {
                    ["now"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    ["aircraft"] = records
                });

                using var ms = new MemoryStream();
                using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
                {
                    var raw = Encoding.UTF8.GetBytes(body);
                    gz.Write(raw, 0, raw.Length);
                }
                var data = ms.ToArray();

                if (data.Length <= maxBytes || chunk.Count == 1)
                {
                    parts.Add(new Part($"aircraft-p{partNo}.json.gz", data, chunk.Count, "application/gzip"));
                    // reserve for the daily credits
                    foreach (var a in chunk)
                        _sent.MarkSent(spec.Id, a.Icao.ToUpperInvariant(), SentRegistry.Day(a.Observed));
                    break;
                }
                chunk = chunk.Take(Math.Max(1, chunk.Count / 2)).ToList();
            }
            return parts;
        }

        return parts;
    }

    /// <summary>
    /// WDGWars envelope: data = base64(json), nonce = 16 hex characters,
    /// sig = HMAC-SHA256(apiKey, nonce + data) as hex.
    /// </summary>
    public static string BuildEnvelope(string apiKey, object payload)
    {
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = false });
        var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        var nonce = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes(apiKey));
        var sig = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(nonce + data))).ToLowerInvariant();
        return JsonSerializer.Serialize(new { data, nonce, sig });
    }

    private List<Part> BuildPayload(TargetSpec spec, TrackInfo track)
    {
        // The background converter caches the result: another upload
        // of the same track does not need to convert the CSV again.
        var cached = LoadCache(spec, track);
        if (cached is not null) return cached;

        var parts = BuildPayloadCore(spec, track);
        SaveCache(spec, track, parts);
        return parts;
    }

    private static string CacheDir(TargetSpec spec, TrackInfo track) =>
        Path.Combine(AppPaths.ConvertedDir, track.Id, spec.Id);

    private List<Part>? LoadCache(TargetSpec spec, TrackInfo track)
    {
        var dir = CacheDir(spec, track);
        var manifest = Path.Combine(dir, "manifest.json");
        if (!File.Exists(manifest)) return null;

        try
        {
            var json = System.Text.Json.JsonSerializer.Deserialize<CacheManifest>(File.ReadAllText(manifest));
            if (json is null || json.Parts.Count == 0) return null;
            if (json.CreatedAt < track.ImportedAt.AddSeconds(-1)) return null;   // Track ist neuer

            var parts = new List<Part>();
            foreach (var p in json.Parts)
            {
                var file = Path.Combine(dir, p.File);
                if (!File.Exists(file)) return null;
                parts.Add(new Part(p.Name, File.ReadAllBytes(file), p.Rows));
            }
            return parts;
        }
        catch
        {
            return null;
        }
    }

    private void SaveCache(TargetSpec spec, TrackInfo track, List<Part> parts)
    {
        if (parts.Count == 0) return;
        try
        {
            var dir = CacheDir(spec, track);
            Directory.CreateDirectory(dir);
            var manifest = new CacheManifest { CreatedAt = DateTimeOffset.Now };
            for (var i = 0; i < parts.Count; i++)
            {
                var file = $"part-{i:D3}.bin";
                File.WriteAllBytes(Path.Combine(dir, file), parts[i].Data);
                manifest.Parts.Add(new CachePart
                {
                    Name = parts[i].Name,
                    File = file,
                    Rows = parts[i].Rows,
                    Bytes = parts[i].Data.Length
                });
            }
            File.WriteAllText(Path.Combine(dir, "manifest.json"),
                System.Text.Json.JsonSerializer.Serialize(manifest));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("converter cache failed: " + ex.Message);
        }
    }

    private sealed class CacheManifest
    {
        public DateTimeOffset CreatedAt { get; set; }
        public List<CachePart> Parts { get; set; } = new();
    }

    private sealed class CachePart
    {
        public string Name { get; set; } = "";
        public string File { get; set; } = "";
        public int Rows { get; set; }
        public long Bytes { get; set; }
    }

    private List<Part> BuildPayloadCore(TargetSpec spec, TrackInfo track)
    {
        var canonical = _tracks.GetCanonicalText(track);
        if (canonical.Length == 0) return new List<Part>();

        switch (spec.Id)
        {
            case TargetRegistry.Wigle:
            {
                var data = Encoding.UTF8.GetBytes(canonical);
                return new List<Part> { new(track.SourceFile.Length > 0 ? track.SourceFile : track.Name + ".csv", data, 0) };
            }
            case TargetRegistry.Wdgw:
            case TargetRegistry.OpenWardrive:
            case TargetRegistry.Local:
            {
                var maxRows = MaxRows(spec);
                var maxBytes = MaxFileBytes(spec);
                return SplitWigle16(canonical, maxRows, maxBytes, track.Name);
            }

            case TargetRegistry.Wardrift:
            {
                var mode = _store.GetOption(spec.Scope, "mode", "csv");
                if (mode == "json")
                {
                    var obs = _tracks.GetObservations(track);
                    return BuildJsonParts(spec, obs, track.Name, 250, 0);
                }
                return SplitWigle16(canonical, MaxRows(spec), MaxFileBytes(spec), track.Name);
            }

            case TargetRegistry.OpenCellId:
            {
                var obs = _tracks.GetObservations(track);
                var cellCsv = PayloadWriter.WriteCellId(obs);
                if (cellCsv.Split('\n').Length <= 2) return new List<Part>();
                var data = Encoding.UTF8.GetBytes(cellCsv);
                var maxBytes = spec.MaxBytesPerRequest > 0 ? spec.MaxBytesPerRequest : 2 * 1024 * 1024;
                if (data.Length <= maxBytes)
                    return new List<Part> { new(track.Name + "-cells.csv", data, 0) };
                return SplitCellId(cellCsv, maxBytes, track.Name);
            }

            case TargetRegistry.BeaconDb:
            {
                var obs = _tracks.GetObservations(track);
                return BuildJsonParts(spec, obs, track.Name, 20_000, spec.MaxBytesPerRequest);
            }

            case TargetRegistry.Thugs:
            {
                var obs = _tracks.GetObservations(track);
                return BuildJsonParts(spec, obs, track.Name,
                    spec.MaxRowsPerRequest > 0 ? spec.MaxRowsPerRequest : 500,
                    spec.MaxBytesPerRequest > 0 ? spec.MaxBytesPerRequest : 1024 * 1024);
            }

            case TargetRegistry.Wdm:
            {
                var obs = _tracks.GetObservations(track);
                return BuildJsonParts(spec, obs, track.Name,
                    spec.MaxRowsPerRequest > 0 ? spec.MaxRowsPerRequest : 500,
                    spec.MaxBytesPerRequest > 0 ? spec.MaxBytesPerRequest : 256 * 1024);
            }

            case TargetRegistry.Wdcc:
            {
                var obs = _tracks.GetObservations(track);
                return BuildJsonParts(spec, obs, track.Name,
                    spec.MaxRowsPerRequest > 0 ? spec.MaxRowsPerRequest : 200, 0);
            }

            default:
                return new List<Part>();
        }
    }

    /// <summary>Splits the canonical Wigle 1.6 CSV into parts - both headers are kept.</summary>
    private static List<Part> SplitWigle16(string canonical, int maxRows, int maxBytes, string name)
    {
        var lines = canonical.Split('\n');
        if (lines.Length < 3)
            return new List<Part> { new(name + ".csv", Encoding.UTF8.GetBytes(canonical), 0) };

        var preamble = lines[0].TrimEnd('\r') + "\n" + lines[1].TrimEnd('\r') + "\n";
        var rows = lines.Skip(2).Where(l => l.Trim().Length > 0).Select(l => l.TrimEnd('\r')).ToList();
        var parts = new List<Part>();
        var idx = 1;

        var sb = new StringBuilder(preamble);
        var count = 0;
        foreach (var row in rows)
        {
            if (count >= maxRows || (sb.Length + row.Length + 1 > maxBytes && count > 0))
            {
                parts.Add(new Part($"{name}-p{idx}.csv", Encoding.UTF8.GetBytes(sb.ToString()), count));
                idx++;
                sb.Clear();
                sb.Append(preamble);
                count = 0;
            }
            sb.Append(row).Append('\n');
            count++;
        }
        if (count > 0)
            parts.Add(new Part($"{name}-p{idx}.csv", Encoding.UTF8.GetBytes(sb.ToString()), count));

        return parts;
    }

    private static List<Part> SplitCellId(string csv, int maxBytes, string name)
    {
        var lines = csv.Split('\n').Where(l => l.Trim().Length > 0).ToList();
        if (lines.Count == 0) return new List<Part>();
        var head = lines[0];
        var parts = new List<Part>();
        var sb = new StringBuilder(head).Append('\n');
        var idx = 1;

        for (var i = 1; i < lines.Count; i++)
        {
            if (sb.Length + lines[i].Length + 1 > maxBytes && sb.Length > head.Length + 1)
            {
                parts.Add(new Part($"{name}-cells-p{idx}.csv", Encoding.UTF8.GetBytes(sb.ToString()), 0));
                idx++;
                sb.Clear();
                sb.Append(head).Append('\n');
            }
            sb.Append(lines[i]).Append('\n');
        }
        if (sb.Length > head.Length + 1)
            parts.Add(new Part($"{name}-cells-p{idx}.csv", Encoding.UTF8.GetBytes(sb.ToString()), 0));
        return parts;
    }

    private List<Part> BuildJsonParts(TargetSpec spec, List<Observation> obs, string name,
        int maxRows, int maxBytes)
    {
        var parts = new List<Part>();
        var idx = 1;
        for (var i = 0; i < obs.Count; i += maxRows)
        {
            var chunk = obs.Skip(i).Take(maxRows).ToList();
            string json = spec.Format switch
            {
                PayloadFormat.BeaconDb => PayloadWriter.BuildBeaconDb(chunk),
                PayloadFormat.Thugs => PayloadWriter.BuildThugs(chunk),
                PayloadFormat.Wdm => PayloadWriter.BuildWdm(chunk, _store.GetOption(spec.Id, "deviceId", "wardrive-hub") ?? "wardrive-hub"),
                PayloadFormat.Wdcc => PayloadWriter.BuildWdcc(chunk),
                PayloadFormat.WardriftJson => PayloadWriter.BuildWardriftJson(chunk,
                    Guid.NewGuid().ToString("D"), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
                _ => "[]"
            };

            var data = Encoding.UTF8.GetBytes(json);
            if (maxBytes > 0 && data.Length > maxBytes && chunk.Count > 1)
            {
                // Halve again if the batch is too big.
                var half = chunk.Take(chunk.Count / 2).ToList();
                var rest = chunk.Skip(chunk.Count / 2).ToList();
                var sub = BuildJsonParts(spec, half, $"{name}-p{idx}", maxRows, maxBytes);
                parts.AddRange(sub);
                parts.AddRange(BuildJsonParts(spec, rest, $"{name}-p{idx}", maxRows, maxBytes));
                return parts;
            }

            parts.Add(new Part($"{name}-{spec.Id}-{idx}.json", data, chunk.Count));
            idx++;
        }
        return parts;
    }

    // ------------------------------------------------------------- HTTP

    // Wann pro Ziel zuletzt eine Anfrage rausging (fuer den Mindestabstand).
    private static readonly ConcurrentDictionary<string, DateTime> _lastSend = new();

    /// <summary>
    /// Mindestabstand zwischen zwei Anfragen je Ziel. WDGWars limitiert auf
    /// 60 Anfragen pro Minute - ohne Takt kommt dort garantiert 429.
    /// </summary>
    private static int MinIntervalMs(TargetSpec spec)
    {
        var scope = spec.Scope ?? spec.Id ?? "";
        if (scope.StartsWith("wdgw", StringComparison.OrdinalIgnoreCase)) return 1500;
        if (scope.StartsWith("wardrift", StringComparison.OrdinalIgnoreCase)) return 1500;
        return 800;
    }

    /// <summary>
    /// Liest aus einer 429-Antwort, wie lange der Server Warten moechte:
    /// zuerst das Feld retry_after, sonst die Formulierung im Text
    /// ("wait 46s", "Try again in 4 seconds").
    /// </summary>
    private static int ParseRateLimitWait(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return 10;

        var fromJson = ExtractString(body, "retry_after");
        if (int.TryParse(fromJson, out var n) && n > 0) return Math.Min(n, 120);

        var m = Regex.Match(body, @"wait\s+for\s+(\d{1,3})\s*(?:s|sec|seconds?)", RegexOptions.IgnoreCase);
        if (!m.Success) m = Regex.Match(body, @"wait\s+(\d{1,3})\s*(?:s\b|sec\b|seconds?\b)", RegexOptions.IgnoreCase);
        if (!m.Success) m = Regex.Match(body, @"in\s+(\d{1,3})\s*seconds?", RegexOptions.IgnoreCase);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var n2) && n2 > 0)
            return Math.Min(n2 + 2, 120);   // kleiner Sicherheitsaufschlag

        return 10;
    }

    private async Task<(bool Ok, string Message, int Exp)> SendAsync(TargetSpec spec, Part part,
        TrackInfo? track, Action<string>? log, CancellationToken ct)
    {
        var key = _store.GetSecret(spec.Scope, spec.Credentials.FirstOrDefault()?.Key ?? "apiKey")
                   ?? _store.GetSecret(spec.Scope, "apiKey")
                   ?? "";

        var req = BuildRequest(spec, part, key);


        // gungnir semantics: 3 attempts, backoff 2/4/8 s on 5xx, network errors
        // and 409 "sequence_conflict" (the same bytes again). A 429 is retried
        // after the pause the server itself asks for.
        HttpResponseMessage? resp = null;
        string lastError = "";

        // Per target a minimum distance between two requests - otherwise the
        // rate limit is hit immediately (WDGWars: 60 requests/minute).
        var interval = MinIntervalMs(spec);
        if (_lastSend.TryGetValue(spec.Scope, out var lastSend))
        {
            var gap = interval - (DateTime.UtcNow - lastSend).TotalMilliseconds;
            if (gap > 0) await Task.Delay((int)gap, ct);
        }
        _lastSend[spec.Scope] = DateTime.UtcNow;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            // Frische Instanz je Versuch: HttpRequestMessage ist single-use,
            // sonst scheitert der zweite Versuch mit "already sent".
            req = BuildRequest(spec, part, key);
            req.Headers.TryAddWithoutValidation("Accept", "application/json");

            try
            {
                resp = await Http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
                if ((int)resp.StatusCode < 500)
                {
                    // Rate limit: the server tells us how long to wait. Honour
                    // that pause and try again - otherwise an upload that only
                    // needs a few seconds of rest is marked as failed.
                    if (resp.StatusCode == HttpStatusCode.TooManyRequests && attempt < 2)
                    {
                        var limitBody = await resp.Content.ReadAsStringAsync(ct);
                        var waitSec = ParseRateLimitWait(limitBody);
                        log?.Invoke($"[{spec.Name}] 429 - Limit erreicht, warte {waitSec:0} s (Vorgabe des Servers) ...");
                        resp.Dispose();
                        resp = null;
                        await Task.Delay(TimeSpan.FromSeconds(waitSec), ct);
                        continue;
                    }

                    // Two uploads on the same key at the same time: retry 409
                    // with exactly the same bytes.
                    if (resp.StatusCode == HttpStatusCode.Conflict && attempt < 2)
                    {
                        var t = await resp.Content.ReadAsStringAsync(ct);
                        if (t.Contains("sequence_conflict", StringComparison.OrdinalIgnoreCase))
                        {
                            lastError = "409 sequence_conflict";
                            resp.Dispose();
                            resp = null;
                            await Task.Delay(TimeSpan.FromSeconds(1 + attempt), ct);
                            continue;
                        }

                        // WDGWars rejects byte-identical files that were already
                        // uploaded. That is not an error - the data is on the
                        // server - and the same request must not be sent twice
                        // (HttpRequestMessage is single-use).
                        if (t.Contains("duplicate_upload", StringComparison.OrdinalIgnoreCase) ||
                            t.Contains("already uploaded", StringComparison.OrdinalIgnoreCase))
                        {
                            resp.Dispose();
                            resp = null;
                            return (false, "duplicate_upload: Datei ist bereits hochgeladen (identischer Inhalt)", 0);
                        }

                        resp = null;
                        return (false, $"409: {t}", 0);
                    }
                    break;
                }
                lastError = $"HTTP {(int)resp.StatusCode}";
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                lastError = "Zeitueberschreitung";
            }
            catch (HttpRequestException ex)
            {
                lastError = ex.Message;
            }

            if (attempt < 2)
            {
                var wait = TimeSpan.FromSeconds(2 * Math.Pow(2, attempt));
                log?.Invoke($"[{spec.Name}] {lastError} - neuer Versuch in {wait.TotalSeconds:0} s ...");
                await Task.Delay(wait, ct);
            }
        }

        if (resp is null)
            return (false, lastError.Length > 0 ? lastError : "Upload fehlgeschlagen", 0);

        using (resp)
        {
            var body = await resp.Content.ReadAsStringAsync(ct);
            var msg = Summarize(resp.StatusCode, body);

            if (resp.StatusCode == HttpStatusCode.OK || resp.StatusCode == HttpStatusCode.Accepted ||
                resp.StatusCode == HttpStatusCode.Created)
            {
                // gungnir: a 200 with ok:true but without any counter counts as
                // an error - the server silently dropped the records.
                if (IsSilentDrop(spec, body))
                {
                    log?.Invoke($"[{spec.Name}] Server hat 200 OK geliefert, aber nichts gezaehlt - als Fehler gewertet");
                    return (false, "Server akzeptierte die Anfrage, hat aber nichts davon gezaehlt", 0);
                }

                var exp = ExtractInt(body, "awarded_exp") + ExtractInt(body, "adsb_exp") + ExtractInt(body, "exp");                log?.Invoke($"[{spec.Name}] OK: {msg}");
                return (true, msg, exp);
            }

            if (resp.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retry = ExtractString(body, "retry_after");
                log?.Invoke($"[{spec.Name}] 429 - Limit erreicht, Rest bleibt liegen: {msg}");
                return (false, $"429 Limit erreicht (retry_after {retry}): {msg}", 0);
            }

            log?.Invoke($"[{spec.Name}] FEHLER {resp.StatusCode}: {msg}");
            return (false, $"{resp.StatusCode}: {msg}", 0);
        }
    }

    private static bool IsSilentDrop(TargetSpec spec, string body)
    {
        // Only meaningful for WDGWars: there the answer counts the records.
        if (spec.Id != TargetRegistry.Wdgw && spec.Id != TargetRegistry.WdgwAdsb &&
            spec.Id != TargetRegistry.WdgwMesh) return false;
        if (body.Length == 0) return false;
        if (!body.Contains("\"ok\"")) return false;                 // kein ok-Feld -> nicht beurteilbar
        var ok = ExtractString(body, "ok");
        if (!ok.Equals("true", StringComparison.OrdinalIgnoreCase)) return false;

        // WDGWars stellt die Datei in eine Warteschlange und antwortet mit
        // einer Job-Id (202, "queued", "poll_url") statt mit Zaehlern. Das ist
        // eine Annahme, kein stillschweigendes Verwerfen.
        if (body.Contains("\"poll_url\"", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("\"queued\"", StringComparison.OrdinalIgnoreCase))
            return false;

        var counters = new[] { "aircraft_imported", "aircraft_already_seen", "meshcore_imported",
                               "meshcore_already_seen", "imported", "captured", "duplicates",
                               "accepted", "saved", "parsed_rows", "accepted_signals" };
        foreach (var c in counters)
        {
            var v = ExtractString(body, c);
            if (v.Length > 0 && v != "0" && !v.Equals("false", StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    private HttpRequestMessage BuildRequest(TargetSpec spec, Part part, string key)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, Endpoint(spec))
        {
            Content = BuildContent(spec, part, key)
        };

        switch (spec.Id)
        {
            case TargetRegistry.Wigle:
            {
                var name = _store.GetSecret(spec.Scope, "apiName") ?? "";
                var token = _store.GetSecret(spec.Scope, "apiToken") ?? "";
                var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{name}:{token}"));
                req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
                break;
            }
            case TargetRegistry.Wdgw:
            case TargetRegistry.Wardrift:
            case TargetRegistry.WdgwAdsb:
            case TargetRegistry.WdgwMesh:
            case TargetRegistry.WardriftAdsb:
                req.Headers.TryAddWithoutValidation("X-API-Key", key);
                if ((spec.Id == TargetRegistry.Wardrift || spec.Id == TargetRegistry.WardriftAdsb) &&
                    _store.GetOption(spec.Scope, "mode", "csv") == "csv")
                    req.Headers.TryAddWithoutValidation("X-File-Name", part.Name);
                break;
            case TargetRegistry.WardriftFile:
            {
                var token = _store.GetSecret(spec.Scope, "sessionToken");
                if (!string.IsNullOrWhiteSpace(token))
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                break;
            }
            case TargetRegistry.Thugs:
            case TargetRegistry.Wdm:
            case TargetRegistry.Wdcc:
            case TargetRegistry.OpenWardrive:
            {
                var token = _store.GetSecret(spec.Scope, "token")
                            ?? _store.GetSecret(spec.Scope, "apiKey")
                            ?? "";
                if (!string.IsNullOrEmpty(token))
                    req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
                break;
            }
            case TargetRegistry.BeaconDb:
            {
                var ua = _store.GetSecret(spec.Scope, "userAgent");
                if (string.IsNullOrWhiteSpace(ua)) ua = "wardrive-hub/1.0";
                req.Headers.TryAddWithoutValidation("User-Agent", ua);
                break;
            }
        }

        return req;
    }

    private HttpContent BuildContent(TargetSpec spec, Part part, string key)
    {
        // Envelope / gzip JSON always go out raw.
        if (spec.Id == TargetRegistry.Local && part.ContentType != "text/csv")
        {
            var raw = new ByteArrayContent(part.Data);
            raw.Headers.ContentType = new MediaTypeHeaderValue(part.ContentType);
            return raw;
        }

        switch (spec.Id)
        {
            case TargetRegistry.Wigle:
            {
                var form = new MultipartFormDataContent();
                var donate = _store.GetOption(spec.Scope, "donate", "false") == "true";
                form.Add(new StringContent(donate ? "on" : "false"), "donate");
                var file = new ByteArrayContent(part.Data);
                file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
                form.Add(file, "file", part.Name);
                return form;
            }
            case TargetRegistry.Wdgw:
            case TargetRegistry.OpenWardrive:
            {
                var form = new MultipartFormDataContent();
                var file = new ByteArrayContent(part.Data);
                file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
                form.Add(file, "file", part.Name);
                return form;
            }
            case TargetRegistry.OpenCellId:
            {
                var form = new MultipartFormDataContent();
                form.Add(new StringContent(key), "key");
                var file = new ByteArrayContent(part.Data);
                file.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                form.Add(file, "datafile", part.Name);
                return form;
            }
            case TargetRegistry.BeaconDb:
            case TargetRegistry.Thugs:
            case TargetRegistry.Wdm:
            case TargetRegistry.Wdcc:
            case TargetRegistry.WdgwAdsb:
            case TargetRegistry.WdgwMesh:
            {
                var json = new ByteArrayContent(part.Data);
                json.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                return json;
            }
            case TargetRegistry.WardriftAdsb:
            {
                // gzip JSON directly as body
                var raw = new ByteArrayContent(part.Data);
                raw.Headers.ContentType = new MediaTypeHeaderValue("application/gzip");
                return raw;
            }
            case TargetRegistry.WardriftFile:
            {
                // multipart with field "file" - as /v1/wardrive/logs expects it
                var form = new MultipartFormDataContent();
                var file = new ByteArrayContent(part.Data);
                file.Headers.ContentType = new MediaTypeHeaderValue(part.ContentType);
                form.Add(file, "file", part.Name);
                return form;
            }
            default:
            {
                // Wardrift: CSV mode sends the CSV raw, JSON mode the envelope.
                if (_store.GetOption(spec.Scope, "mode", "csv") == "json")
                {
                    var json = new ByteArrayContent(part.Data);
                    json.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    return json;
                }
                var raw = new ByteArrayContent(part.Data);
                raw.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
                return raw;
            }
        }
    }

    private static string Endpoint(TargetSpec spec) => spec.Id switch
    {
        TargetRegistry.Wigle => "https://api.wigle.net/api/v2/file/upload",
        TargetRegistry.Wdgw => "https://wdgwars.pl/api/upload-csv",
        TargetRegistry.WdgwAdsb => "https://wdgwars.pl/endpoint/upload/",
        TargetRegistry.WdgwMesh => "https://wdgwars.pl/endpoint/upload/",
        TargetRegistry.Wardrift => "https://wardrift.net/v1/ingest/signals",
        TargetRegistry.WardriftAdsb => "https://wardrift.net/v1/ingest/signals",
        TargetRegistry.WardriftFile => "https://wardrift.net/v1/wardrive/logs",
        TargetRegistry.OpenCellId => "https://opencellid.org/measure/uploadCsv",
        TargetRegistry.BeaconDb => "https://api.beacondb.net/v2/geosubmit",
        TargetRegistry.Thugs => "https://wardrive.thugs.red/api/v1/ingest",
        TargetRegistry.Wdm => "https://wardrivingmapper.com/api/v1/scans",
        TargetRegistry.Wdcc => "https://wardriving.cc/api/captures",
        TargetRegistry.OpenWardrive => "https://cache.api.openwardrive.com/api/uploads",
        TargetRegistry.Local => "http://127.0.0.1:8788/hub-upload",
        _ => "https://example.invalid/"
    };

    private static string Summarize(HttpStatusCode code, string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return code.ToString();

        var parts = new List<string>();
        foreach (var key in new[] { "error", "message", "detail", "reason" })
        {
            var v = ExtractString(body, key);
            if (!string.IsNullOrEmpty(v)) parts.Add(v);
        }
        foreach (var key in new[] { "imported", "captured", "duplicates", "accepted", "rejected", "saved",
                                    "no_gps", "bad_rows", "parsed_rows", "accepted_signals", "skipped_rows",
                                    "canonicalNetworks", "validRows", "awarded_exp", "adsb_count", "adsb_exp",
                                    "awarded_influence" })
        {
            var v = ExtractString(body, key);
            if (!string.IsNullOrEmpty(v)) parts.Add($"{key}={v}");
        }
        if (parts.Count == 0) return body.Length > 220 ? body[..220] : body;
        return string.Join(", ", parts);
    }

    private static string ExtractString(string json, string key)
    {
        var needle = "\"" + key + "\"";
        var i = json.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
        if (i < 0) return "";
        var j = json.IndexOf(':', i + needle.Length);
        if (j < 0) return "";
        j++;
        while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
        if (j >= json.Length) return "";

        if (json[j] == '"')
        {
            var end = json.IndexOf('"', j + 1);
            if (end < 0) return "";
            return json[(j + 1)..end];
        }
        if (json[j] == '{' || json[j] == '[') return "";
        var end2 = j;
        while (end2 < json.Length && json[end2] != ',' && json[end2] != '}' && json[end2] != ']') end2++;
        return json[j..end2].Trim();
    }

    private static int ExtractInt(string json, string key)
    {
        var s = ExtractString(json, key);
        return int.TryParse(s, out var v) ? v : 0;
    }

    // ------------------------------------------------------------- Test

    /// <summary>Checks the stored credentials (as far as a read endpoint exists).</summary>
    public async Task<TargetTestResult> TestAsync(TargetSpec spec, CancellationToken ct = default)
    {
        static TargetTestResult Ok(string msg) => new() { Ok = true, Message = msg };
        static TargetTestResult Fail(string msg) => new() { Ok = false, Message = msg };

        try
        {
            switch (spec.Id)
            {
                case TargetRegistry.Wdgw:
                {
                    var key = _store.GetSecret(spec.Id, "apiKey");
                    if (string.IsNullOrWhiteSpace(key)) return Fail("Kein API-Key hinterlegt");
                    using var req = new HttpRequestMessage(HttpMethod.Get, "https://wdgwars.pl/api/me");
                    req.Headers.TryAddWithoutValidation("X-API-Key", key);
                    using var resp = await Http.SendAsync(req, ct);
                    var body = await resp.Content.ReadAsStringAsync(ct);
                    return resp.IsSuccessStatusCode
                        ? Ok($"Key akzeptiert - {Summarize(resp.StatusCode, body)}")
                        : Fail($"Key abgelehnt (HTTP {(int)resp.StatusCode}): {Summarize(resp.StatusCode, body)}");
                }
                case TargetRegistry.OpenCellId:
                {
                    var key = _store.GetSecret(spec.Id, "apiKey");
                    if (string.IsNullOrWhiteSpace(key)) return Fail("Kein API-Key hinterlegt");
                    using var req = new HttpRequestMessage(HttpMethod.Get,
                        $"https://opencellid.org/cell/get?key={Uri.EscapeDataString(key)}&format=json");
                    using var resp = await Http.SendAsync(req, ct);
                    return resp.IsSuccessStatusCode
                        ? Ok("Key akzeptiert")
                        : Fail($"Key abgelehnt (HTTP {(int)resp.StatusCode})");
                }
                case TargetRegistry.BeaconDb:
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.beacondb.net/v2/geosubmit")
                    {
                        Content = new StringContent("{\"items\":[]}", Encoding.UTF8, "application/json")
                    };
                    var ua = _store.GetSecret(spec.Id, "userAgent");
                    if (!string.IsNullOrWhiteSpace(ua)) req.Headers.TryAddWithoutValidation("User-Agent", ua);
                    using var resp = await Http.SendAsync(req, ct);
                    return resp.IsSuccessStatusCode
                        ? Ok("Dienst erreichbar (kein Konto noetig)")
                        : Fail($"HTTP {(int)resp.StatusCode}: {Summarize(resp.StatusCode, await resp.Content.ReadAsStringAsync(ct))}");
                }
                case TargetRegistry.Thugs:
                {
                    var token = _store.GetSecret(spec.Id, "token");
                    if (string.IsNullOrWhiteSpace(token)) return Fail("Kein Token hinterlegt");
                    if (!token.StartsWith("wdrv_")) return Fail("Token sieht nicht aus wie ein wdrv_-Token");
                    return Ok("Token-Format passt (wdrv_...)");
                }
                case TargetRegistry.Wdm:
                {
                    var key = _store.GetSecret(spec.Id, "apiKey");
                    if (string.IsNullOrWhiteSpace(key)) return Fail("Kein API-Key hinterlegt");
                    if (key.Length < 20) return Fail("Key ist zu kurz");
                    return Ok("Key-Format passt");
                }
                case TargetRegistry.Wdcc:
                {
                    var token = _store.GetSecret(spec.Id, "token");
                    if (string.IsNullOrWhiteSpace(token)) return Ok("Ohne Token wird anonym hochgeladen - erlaubt");
                    return Ok("Token hinterlegt");
                }
                case TargetRegistry.Wigle:
                {
                    var name = _store.GetSecret(spec.Id, "apiName");
                    var token = _store.GetSecret(spec.Id, "apiToken");
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(token))
                        return Fail("API Name und/oder Token fehlen");
                    return Ok("Name und Token gesetzt (WiGLE hat keinen Lese-Test ohne Upload)");
                }
                case TargetRegistry.Wardrift:
                {
                    var key = _store.GetSecret(spec.Id, "apiKey");
                    if (string.IsNullOrWhiteSpace(key)) return Fail("Kein API-Key hinterlegt");
                    if (!key.StartsWith("wdk_")) return Fail("Key sieht nicht aus wie ein wdk_-Key");
                    return Ok("Key-Format passt (wdk_...)");
                }
                default:
                    return Ok("Kein Test-Endpunkt hinterlegt");            }
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
    }
}
