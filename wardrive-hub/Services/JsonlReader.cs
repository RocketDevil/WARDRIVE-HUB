using System.Text.Json;

namespace WardriveHub.Services;

/// <summary>
///   Reads wardrive data from .jsonl / .ndjson (one JSON object per line) and
///   maps it onto the canonical <see cref="Observation"/> used everywhere else,
///   so the regular converters and upload targets work unchanged.
///
///   Field names are matched through an alias table, because every tool spells
///   them differently: mac/bssid/macAddress, ssid/networkName, rssi/signal/dbm,
///   lat/latitude, lon/lng/longitude, ts/time/timestamp/firstSeen ...
/// </summary>
public static class JsonlReader
{
    // order = priority: the first name found in the object wins
    private static readonly Dictionary<string, string[]> Alias = new()
    {
        ["Mac"]   = ["mac", "bssid", "macAddress", "mac_address", "addr", "address", "stationMac", "clientMac"],
        ["Ssid"]  = ["ssid", "networkName", "network", "essid", "beaconSsid", "name"],
        ["Auth"]  = ["auth", "authMode", "auth_mode", "security", "encryption", "enc", "capability"],
        ["Seen"]  = ["ts", "time", "timestamp", "firstSeen", "first_seen", "seen", "date", "datetime", "observed", "capturedAt"],
        ["Chan"]  = ["channel", "chan", "ch"],
        ["Freq"]  = ["frequency", "freq", "mhz"],
        ["Rssi"]  = ["rssi", "signal", "signalDbm", "dbm", "level", "power", "sig"],
        ["Lat"]   = ["lat", "latitude", "currentLatitude", "gpsLat", "gps_lat", "y"],
        ["Lon"]   = ["lon", "lng", "longitude", "currentLongitude", "gpsLon", "gps_lon", "long", "x"],
        ["Alt"]   = ["alt", "altitude", "altitudeMeters", "height", "elev"],
        ["Acc"]   = ["accuracy", "accuracyMeters", "acc", "precision"],
        ["Type"]  = ["type", "radio", "radioType", "band"],
    };

    public static ParsedCsv Parse(string text)
    {
        var result = new ParsedCsv { Format = SourceFormat.Jsonl };
        if (string.IsNullOrWhiteSpace(text))
        {
            result.Note = "leere Datei";
            return result;
        }

        var noGps = 0;
        var noMac = 0;
        var broken = 0;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0) continue;
            result.TotalRows++;

            JsonDocument doc;
            try { doc = JsonDocument.Parse(line); }
            catch { broken++; continue; }

            using (doc)
            {
                if (doc.RootElement.ValueKind != JsonValueKind.Object) { broken++; continue; }

                // one pass over the properties, first alias match wins
                var found = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in doc.RootElement.EnumerateObject())
                {
                    foreach (var (key, names) in Alias)
                    {
                        if (found.ContainsKey(key)) continue;
                        foreach (var n in names)
                        {
                            if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase))
                            {
                                found[key] = p.Value;
                                break;
                            }
                        }
                    }
                }

                if (!found.TryGetValue("Lat", out var latEl) || !found.TryGetValue("Lon", out var lonEl))
                { noGps++; continue; }

                var lat = ToDouble(latEl);
                var lon = ToDouble(lonEl);
                if (lat is null || lon is null || lat < -90 || lat > 90 || lon < -180 || lon > 180)
                { noGps++; continue; }

                if (!found.TryGetValue("Mac", out var macEl) || string.IsNullOrWhiteSpace(ToString(macEl)))
                { noMac++; continue; }

                var obs = new Observation
                {
                    Lat = lat,
                    Lon = lon,
                    Mac = ToString(macEl) ?? "",
                    Ssid = ToString(found.GetValueOrDefault("Ssid")) ?? "",
                };

                var auth = ToString(found.GetValueOrDefault("Auth"));
                if (!string.IsNullOrWhiteSpace(auth)) obs.AuthMode = CsvParser.NormalizeAuth(auth);

                var type = ToString(found.GetValueOrDefault("Type"));
                obs.Type = CsvParser.NormalizeType(type ?? "", obs.Ssid);

                var chan = ToInt(found.GetValueOrDefault("Chan"));
                if (chan is int c) obs.Channel = c;

                var freq = ToInt(found.GetValueOrDefault("Freq"));
                if (freq is int f) obs.Frequency = f;
                else if (chan is int cc) obs.Frequency = CsvParser.ChannelToMhz(cc);

                var rssi = ToInt(found.GetValueOrDefault("Rssi"));
                obs.Rssi = rssi ?? -100;

                var alt = ToDouble(found.GetValueOrDefault("Alt"));
                if (alt is double a) obs.Alt = a;
                var acc = ToDouble(found.GetValueOrDefault("Acc"));
                if (acc is double ac) obs.Acc = ac;

                var seen = found.GetValueOrDefault("Seen");
                if (seen.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                {
                    var s = ToString(seen);
                    if (!string.IsNullOrWhiteSpace(s)) obs.Time = ParseTime(s);
                }

                result.Observations.Add(obs);
            }
        }

        if (broken > 0 || noGps > 0 || noMac > 0)
        {
            var parts = new List<string>();
            if (broken > 0) parts.Add($"{broken} Zeilen waren kein gueltiges JSON");
            if (noGps > 0) parts.Add($"{noGps} ohne Position verworfen");
            if (noMac > 0) parts.Add($"{noMac} ohne MAC verworfen");
            result.Note = string.Join(", ", parts);
        }

        return result;
    }

    // ------------------------------------------------------------ helpers

    private static string? ToString(JsonElement e) =>
        e.ValueKind switch
        {
            JsonValueKind.String => e.GetString(),
            JsonValueKind.Number => e.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };

    private static double? ToDouble(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out var d)) return d;
        var s = ToString(e);
        if (string.IsNullOrWhiteSpace(s)) return null;
        return double.TryParse(s, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private static int? ToInt(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var i)) return i;
        var d = ToDouble(e);
        return d is null ? null : (int)Math.Round(d.Value);
    }

    private static DateTimeOffset? ParseTime(string s)
    {
        s = s.Trim();
        if (s.Length == 0) return null;

        // epoch seconds / milliseconds
        if (long.TryParse(s, out var epoch))
        {
            if (epoch > 1_000_000_000_000) epoch /= 1000;             // ms -> s
            if (epoch is > 0 and < 4_102_444_800)                      // 1970 .. 2100
                return DateTimeOffset.FromUnixTimeSeconds(epoch);
            return null;
        }

        // ISO-8601 or "yyyy-MM-dd HH:mm:ss"
        if (DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var dto))
            return dto;

        return CsvParser.ParseTime(s);
    }
}
