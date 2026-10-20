using System.Globalization;
using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Liest Flugzeug-Daten in den Formaten, die Muninn (Yggdrasil-AI-labs) liest:
///  - readsb / tar1090 / dump1090:  { "now": ..., "aircraft": [ ... ] }
///  - ADS-B Exchange v2:            { "ac": [ ... ] }
///  - NDJSON (readsb --json-port):  ein JSON-Objekt pro Zeile
///  - VRS AircraftList.json:        { "acList": [ { "Icao":.., "Lat":.., "Long":.. } ] }
///  - Stratux /traffic:             { "00ABD971": { "Icao_addr": .., "Lat": .. } }
///  - SBS/BaseStation CSV (.log, .sbs)
///  - PortaPack Mayhem-Log (ADSB.TXT)
///
/// Wie Muninn werden die Meldungen je ICAO zu einem Datensatz zusammengefasst.
/// </summary>
public static class AdsbParser
{
    // ------------------------------------------------------------- Auto

    public static List<AircraftRecord> ParseAny(string text, string? hint = null)
    {
        var trimmed = text.TrimStart();
        if (trimmed.Length == 0) return new List<AircraftRecord>();

        var h = (hint ?? "").ToLowerInvariant();
        if (h.Contains("sbs") || h.EndsWith(".log") || h.EndsWith(".sbs"))
            return ParseSbs(text);
        if (h.Contains("mayhem") || text.Contains("ICAO:"))
            return ParseMayhem(text);
        if (h.Contains("stratux"))
            return ParseStratux(text);
        if (h.Contains("vrs"))
            return ParseVrs(text);
        if (h.Contains("ndjson"))
            return ParseNdjson(text);

        if (trimmed.StartsWith("{"))
        {
            // Ein JSON-Objekt: je nach Inhalt Stratux, VRS, dump1090 oder ADSBX.
            // NDJSON (mehrere Objekte) faellt hier durch - dann unten als Zeilen.
            try
            {
                using var probe = JsonDocument.Parse(trimmed);
                var root = probe.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("acList", out _)) return ParseVrs(text);
                    if (root.TryGetProperty("aircraft", out _)) return ParseDump1090(text);
                    if (root.TryGetProperty("ac", out _)) return ParseAdsbx(text);
                    // Stratux-Dict: Werte sind Objekte mit Icao_addr
                    foreach (var p in root.EnumerateObject())
                    {
                        if (p.Value.ValueKind == JsonValueKind.Object && p.Value.TryGetProperty("Icao_addr", out _))
                            return ParseStratux(text);
                    }
                }
                return ParseDump1090(text);
            }
            catch (JsonException)
            {
                return ParseNdjson(text);
            }
        }

        // Zeilenweise JSON?
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length > 0 && lines[0].TrimStart().StartsWith("{"))
            return ParseNdjson(text);

        return ParseSbs(text);
    }

    // ------------------------------------------------------------- dump1090

    public static List<AircraftRecord> ParseDump1090(string json)
    {
        var list = new List<AircraftRecord>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var now = GetDouble(root, "now") ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in root.EnumerateArray())
            {
                var rec = FromDump1090(el, now);
                if (rec is not null) list.Add(rec);
            }
            return list;
        }

        if (!root.TryGetProperty("aircraft", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var el in arr.EnumerateArray())
        {
            var rec = FromDump1090(el, now);
            if (rec is not null) list.Add(rec);
        }
        return list;
    }

    /// <summary>ADS-B Exchange v2: { "ac": [ ... ], "now": ms }</summary>
    public static List<AircraftRecord> ParseAdsbx(string json)
    {
        var list = new List<AircraftRecord>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var nowMs = GetDouble(root, "now");
        var now = nowMs.HasValue
            ? (nowMs.Value > 1_000_000_000_000 ? nowMs.Value / 1000 : nowMs.Value)
            : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        if (!root.TryGetProperty("ac", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var el in arr.EnumerateArray())
        {
            var rec = FromDump1090(el, now);
            if (rec is not null) list.Add(rec);
        }
        return list;
    }

    /// <summary>NDJSON: ein JSON-Objekt pro Zeile (readsb --json-port).</summary>
    public static List<AircraftRecord> ParseNdjson(string text)
    {
        var list = new List<AircraftRecord>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length < 2 || line[0] != '{') continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var rec = FromDump1090(doc.RootElement, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                if (rec is not null) list.Add(rec);
            }
            catch (JsonException) { }
        }
        return list;
    }

    private static AircraftRecord? FromDump1090(JsonElement el, double now)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;

        var hex = (GetString(el, "hex", "Hex", "HEX", "icao", "Icao", "ICAO", "addr") ?? "")
            .Trim().TrimStart('~').ToLowerInvariant();
        if (hex.Length == 0) return null;

        var lat = GetDouble(el, "lat", "Lat", "LAT");
        var lon = GetDouble(el, "lon", "Lon", "LON", "long", "Long", "lng", "Lng");
        if (lat is < -90 or > 90) lat = null;
        if (lon is < -180 or > 180) lon = null;

        var seen = GetDouble(el, "seen");
        var observed = DateTimeOffset.FromUnixTimeSeconds((long)(now - (seen ?? 0)));
        if (observed > DateTimeOffset.UtcNow.AddMinutes(5)) observed = DateTimeOffset.UtcNow;

        return new AircraftRecord
        {
            Icao = hex,
            Callsign = (GetString(el, "flight", "callsign", "Call", "Callsign", "Flight") ?? "").Trim(),
            Lat = lat,
            Lon = lon,
            AltFt = (int?)GetDouble(el, "alt_baro", "altitude", "alt", "Alt"),
            SpeedKt = (int?)GetDouble(el, "gs", "speed", "Speed", "Spd"),
            Heading = (int?)GetDouble(el, "track", "heading", "Track", "Trak", "hdg"),
            Squawk = (GetString(el, "squawk", "Squawk") ?? "").Trim(),
            Seen = seen,
            Observed = observed,
            Messages = (int?)GetDouble(el, "messages") ?? 1
        };
    }

    // ------------------------------------------------------------- VRS

    public static List<AircraftRecord> ParseVrs(string json)
    {
        var list = new List<AircraftRecord>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("acList", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return list;

        foreach (var el in arr.EnumerateArray())
        {
            var hex = (GetString(el, "Icao", "icao", "hex", "Hex") ?? "").Trim().ToLowerInvariant();
            if (hex.Length == 0) continue;

            list.Add(new AircraftRecord
            {
                Icao = hex,
                Callsign = (GetString(el, "Call", "callsign", "Flight", "flight") ?? "").Trim(),
                Lat = GetDouble(el, "Lat", "lat"),
                Lon = GetDouble(el, "Long", "Lon", "lon", "Lng"),
                AltFt = (int?)GetDouble(el, "Alt", "alt_baro", "altitude"),
                SpeedKt = (int?)GetDouble(el, "Spd", "gs", "speed"),
                Heading = (int?)GetDouble(el, "Trak", "track", "heading"),
                Squawk = (GetString(el, "Sqn", "squawk") ?? "").Trim(),
                Observed = DateTimeOffset.UtcNow
            });
        }
        return list;
    }

    // ------------------------------------------------------------- Stratux

    public static List<AircraftRecord> ParseStratux(string json)
    {
        var list = new List<AircraftRecord>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.ValueKind != JsonValueKind.Object) return list;

        foreach (var p in root.EnumerateObject())
        {
            var el = p.Value;
            if (el.ValueKind != JsonValueKind.Object) continue;

            // Icao_addr ist eine Zahl: 00ABD971 -> 11262321 -> "00abd971"
            var hex = "";
            var addr = GetDouble(el, "Icao_addr", "IcaoAddr");
            if (addr.HasValue)
                hex = ((long)addr.Value).ToString("X6").ToLowerInvariant();
            if (hex.Length == 0)
                hex = (GetString(el, "Icao", "icao", "hex") ?? p.Name).Trim().ToLowerInvariant();
            if (hex.Length == 0) continue;

            var valid = GetDouble(el, "Position_valid", "PositionValid");
            double? lat = GetDouble(el, "Lat", "lat");
            double? lon = GetDouble(el, "Lng", "Lon", "lon");
            if (valid.HasValue && valid.Value == 0) { lat = null; lon = null; }

            list.Add(new AircraftRecord
            {
                Icao = hex,
                Callsign = (GetString(el, "Tail", "Callsign", "Call") ?? "").Trim(),
                Lat = lat,
                Lon = lon,
                AltFt = (int?)GetDouble(el, "Alt", "alt_baro", "altitude"),
                SpeedKt = (int?)GetDouble(el, "Speed", "gs", "speed"),
                Heading = (int?)GetDouble(el, "Track", "track", "heading"),
                Observed = DateTimeOffset.UtcNow
            });
        }
        return list;
    }

    // ------------------------------------------------------------- SBS

    /// <summary>
    /// SBS/BaseStation CSV: 22 Spalten, Feld 4 = Hex, 14/15 = Lat/Lon.
    /// Die Meldungstypen (1 = Ident, 3 = Position, 4 = Velocity) werden je
    /// Flugzeug zusammengefasst.
    /// </summary>
    public static List<AircraftRecord> ParseSbs(string text)
    {
        var merged = new Dictionary<string, AircraftRecord>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || !line.StartsWith("MSG,", StringComparison.OrdinalIgnoreCase)) continue;
            var f = line.Split(',');
            if (f.Length < 16) continue;

            var hex = f[4].Trim().ToLowerInvariant();
            if (hex.Length < 6) continue;

            if (!merged.TryGetValue(hex, out var rec))
            {
                rec = new AircraftRecord { Icao = hex };
                merged[hex] = rec;
                order.Add(hex);
            }

            var type = f[1].Trim();
            if (type == "1" || type == "8")
            {
                rec.Callsign = f[10].Trim();
            }
            else if (type == "3" || type == "4" || type == "5" || type == "6" || type == "7")
            {
                if (double.TryParse(f[14], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) &&
                    double.TryParse(f[15], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
                {
                    rec.Lat = lat;
                    rec.Lon = lon;
                }
                if (double.TryParse(f[11], NumberStyles.Float, CultureInfo.InvariantCulture, out var alt))
                    rec.AltFt = (int)alt;
                if (double.TryParse(f[12], NumberStyles.Float, CultureInfo.InvariantCulture, out var gs))
                    rec.SpeedKt = (int)gs;
                if (double.TryParse(f[13], NumberStyles.Float, CultureInfo.InvariantCulture, out var trk))
                    rec.Heading = (int)trk;
            }

            if (f.Length > 17) rec.Squawk = f[17].Trim();

            if (f.Length > 9)
            {
                var date = f[6].Trim().Replace('/', '-');
                var time = f[7].Trim();
                if (DateTimeOffset.TryParseExact($"{date} {time}", "yyyy-MM-dd HH:mm:ss.fff",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
                    rec.Observed = dto;
            }
        }

        return order.Select(k => merged[k]).ToList();
    }

    // ------------------------------------------------------------- Mayhem

    /// <summary>
    /// PortaPack-Mayhem-Log:
    /// "8DA39EF2... ICAO:A39EF2 EJM333 Alt:40000 Lat:41.65 Lon:-81.97 Type:1 Hdg:286 GS:393 Vrate:-128"
    /// Auch die RocketGod-Variante mit Zeitstempel und [Rufzeichen] wird gelesen.
    /// </summary>
    public static List<AircraftRecord> ParseMayhem(string text)
    {
        var merged = new Dictionary<string, AircraftRecord>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length < 20) continue;

            var icao = Match(line, @"ICAO:([0-9A-Fa-f]{5,6})");
            if (icao.Length == 0) continue;

            // Muninn verlangt das Label "GS:" - Zeilen mit "Spd:" (andere
            // H4M-Variante) werden verworfen.
            if (!line.Contains("GS:")) continue;

            icao = icao.ToLowerInvariant();

            if (!merged.TryGetValue(icao, out var rec))
            {
                rec = new AircraftRecord { Icao = icao };
                merged[icao] = rec;
                order.Add(icao);
            }

            // Rufzeichen: entweder [RUFZEICHEN] oder der erste freie Token
            // nach "ICAO:xxx" (Labels wie "Squawk:1234" enthalten einen Doppelpunkt).
            var call = Match(line, @"\[([A-Za-z0-9 \-]{2,8})\]");
            if (call.Length == 0)
            {
                // Rest der Zeile hinter "ICAO:<hex>"
                var mAfter = System.Text.RegularExpressions.Regex.Match(line,
                    @"ICAO:[0-9A-Fa-f]{5,6}\s+(.*)$");
                var after = mAfter.Success ? mAfter.Groups[1].Value : "";
                foreach (var tok in after.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (tok.Contains(':')) continue;                 // Label
                    if (tok.Length is < 2 or > 8) continue;         // keine Marke
                    if (char.IsDigit(tok[0])) continue;              // z.B. "1234"
                    call = tok;
                    break;
                }
            }
            if (call.Length > 0) rec.Callsign = call.Trim();

            rec.Lat = Num(line, @"Lat:(-?\d+\.?\d*)");
            rec.Lon = Num(line, @"Lon:(-?\d+\.?\d*)");
            rec.AltFt = (int?)Num(line, @"Alt:(-?\d+)");
            rec.SpeedKt = (int?)Num(line, @"GS:(-?\d+)");
            rec.Heading = (int?)Num(line, @"Hdg:(-?\d+)");
            var sq = Match(line, @"Squawk:(\d+)");
            if (sq.Length > 0) rec.Squawk = sq;

            // Zeitstempel (RocketGod-Variante): 14 Ziffern am Zeilenanfang
            if (line.Length >= 14 && long.TryParse(line[..14], out var ts))
            {
                if (DateTimeOffset.TryParseExact(line[..14], "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
                    rec.Observed = dto;
            }
        }

        return order.Select(k => merged[k]).ToList();
    }

    private static string Match(string s, string pattern)
    {
        var m = System.Text.RegularExpressions.Regex.Match(s, pattern);
        return m.Success ? m.Groups[1].Value : "";
    }

    private static double? Num(string s, string pattern)
    {
        var v = Match(s, pattern);
        return v.Length > 0 && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? d : null;
    }

    // ------------------------------------------------------------- Helfer

    public static string? GetString(JsonElement el, params string[] names)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        foreach (var n in names)
        {
            if (!el.TryGetProperty(n, out var v)) continue;
            switch (v.ValueKind)
            {
                case JsonValueKind.String: return v.GetString();
                case JsonValueKind.Number: return v.ToString();
                default: return null;
            }
        }
        return null;
    }

    public static double? GetDouble(JsonElement el, params string[] names)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        foreach (var n in names)
        {
            if (!el.TryGetProperty(n, out var v)) continue;
            switch (v.ValueKind)
            {
                case JsonValueKind.Number:
                    return v.TryGetDouble(out var d) ? d : null;
                case JsonValueKind.String:
                    var s = v.GetString();
                    if (string.IsNullOrWhiteSpace(s)) return null;
                    if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var ds)) return ds;
                    return null;
            }
        }
        return null;
    }
}
