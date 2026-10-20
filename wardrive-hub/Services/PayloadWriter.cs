using System.Globalization;
using System.Text;
using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Schreibt Beobachtungen in die Ziel-Formate.
/// Wigle 1.6 ist das kanonische Format - daraus erzeugt der Background-Converter
/// die abweichenden Formate (Cell-CSV, JSON-Payloads).
/// </summary>
public static class PayloadWriter
{
    public const string Wigle16Header =
        "MAC,SSID,AuthMode,FirstSeen,Channel,Frequency,RSSI,CurrentLatitude,CurrentLongitude," +
        "AltitudeMeters,AccuracyMeters,RCOIs,MfgrId,Type";

    public static string Wigle16Preamble(string app = "wardrive-hub", string model = "PURE") =>
        $"WigleWifi-1.6,appRelease={app},model={model},release=1.0,device={model},display={model}," +
        $"board={model},brand=PURE,star=Sol,body=4,subBody=0";

    // ------------------------------------------------------------- CSV

    /// <summary>
    /// dump1090-fa / readsb JSON - die Form, die das WDGWars-Webformular per
    /// Drag&amp;Drop annimmt (und der Wardrift-Dateipfad).
    /// </summary>
    public static string WriteDump1090Fa(IEnumerable<AircraftRecord> aircraft)
    {
        var list = aircraft.ToList();
        var sb = new StringBuilder(1 << 16);
        sb.Append("{\n");
        sb.Append("  \"now\": ").Append(Num(DateTimeOffset.UtcNow.ToUnixTimeSeconds()))
          .Append(",\n  \"messages\": ").Append(list.Count).Append(",\n");
        sb.Append("  \"aircraft\": [\n");

        for (var i = 0; i < list.Count; i++)
        {
            var a = list[i];
            sb.Append("    {");
            sb.Append("\"hex\": \"").Append(a.Icao.ToLowerInvariant()).Append('"');
            if (a.Callsign.Length > 0)
                sb.Append(", \"flight\": \"").Append(Esc(a.Callsign)).Append('"');
            if (a.Lat.HasValue) sb.Append(", \"lat\": ").Append(Num(a.Lat));
            if (a.Lon.HasValue) sb.Append(", \"lon\": ").Append(Num(a.Lon));
            sb.Append(", \"alt_baro\": ").Append(a.AltFt ?? 0);
            sb.Append(", \"gs\": ").Append(a.SpeedKt ?? 0);
            sb.Append(", \"track\": ").Append(a.Heading ?? 0);
            sb.Append(", \"seen\": 0, \"seen_pos\": 0");
            sb.Append(", \"messages\": ").Append(a.Messages <= 0 ? 1 : a.Messages);
            sb.Append('}');
            if (i < list.Count - 1) sb.Append(',');
            sb.Append('\n');
        }

        sb.Append("  ]\n}\n");
        return sb.ToString();
    }

    public static string WriteWigle16(IEnumerable<Observation> obs, string app = "wardrive-hub")
    {
        var sb = new StringBuilder(1 << 16);
        sb.Append(Wigle16Preamble(app)).Append('\n');
        sb.Append(Wigle16Header).Append('\n');

        foreach (var o in obs)
        {
            sb.Append(NormMac(o.Mac)).Append(',');
            sb.Append(Esc(o.Ssid)).Append(',');
            sb.Append(Esc(o.AuthMode)).Append(',');
            sb.Append(FormatTime(o.Time)).Append(',');
            sb.Append(o.Channel.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(o.Frequency.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(o.Rssi.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(Num(o.Lat)).Append(',');
            sb.Append(Num(o.Lon)).Append(',');
            sb.Append(Num(o.Alt)).Append(',');
            sb.Append(Num(o.Acc)).Append(',');
            sb.Append(Esc(o.Rcoi)).Append(',');
            sb.Append(Esc(o.MfgrId)).Append(',');
            sb.Append(o.Type).Append('\n');
        }
        return sb.ToString();
    }

    public static string WriteWigle1(IEnumerable<Observation> obs)
    {
        var sb = new StringBuilder(1 << 16);
        sb.Append("WigleFi,TestDate,Time,SSID,BSSID,RadioMode,Channel,Latitude,Longitude,Altitude,")
          .Append("Signal,Noise,Address,Type,UCI,LastSeen,NetBlock,DHCPHostname,Vendor\n");

        foreach (var o in obs)
        {
            var t = o.Time ?? DateTimeOffset.UnixEpoch;
            sb.Append("WigleFi,")
              .Append(t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(',')
              .Append(t.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
              .Append(Esc(o.Ssid)).Append(',')
              .Append(NormMac(o.Mac)).Append(',')
              .Append(o.Type.Equals("WIFI", StringComparison.OrdinalIgnoreCase) ? "WIFI" : o.Type).Append(',')
              .Append(o.Channel.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Num(o.Lat)).Append(',')
              .Append(Num(o.Lon)).Append(',')
              .Append(Num(o.Alt)).Append(',')
              .Append(o.Rssi.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(o.Noise.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Esc(o.Address)).Append(',')
              .Append(AuthToV1(o.AuthMode)).Append(',')
              .Append(Esc(o.Uci)).Append(',')
              .Append(t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(',')
              .Append("Y").Append(',')
              .Append(Esc(o.Vendor)).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>OpenCellID: mcc,mnc,lac,cellid,lon,lat,signal,measured_at,rating,speed,direction,act,ta,psc,tac,pci,sid,nid,bid</summary>
    public static string WriteCellId(IEnumerable<Observation> obs)
    {
        var sb = new StringBuilder(1 << 15);
        sb.Append("mcc,mnc,lac,cellid,lon,lat,signal,measured_at,rating,speed,direction,act,ta,psc,tac,pci,sid,nid,bid\n");

        foreach (var o in obs)
        {
            if (!o.IsCell || !o.HasGps) continue;
            var key = ParseCellKey(o.Mac);
            if (key is null) continue;

            sb.Append(key.Mcc.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(key.Mnc.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(key.Lac.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(key.CellId.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Num(o.Lon)).Append(',')
              .Append(Num(o.Lat)).Append(',')
              .Append(o.Rssi.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(FormatTime(o.Time)).Append(',')
              .Append("0").Append(',')
              .Append("0").Append(',')
              .Append("0").Append(',')
              .Append("0").Append(',')
              .Append("0").Append(',')
              .Append("0").Append(',')
              .Append("0").Append(',')
              .Append(key.Sid.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(key.Nid.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(key.Bid.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------- JSON

    public static string BuildBeaconDb(IEnumerable<Observation> obs)
    {
        var groups = obs.Where(o => o.HasGps)
            .GroupBy(o => (Lat: Math.Round(o.Lat!.Value, 5), Lon: Math.Round(o.Lon!.Value, 5)));

        var items = new List<object>();
        foreach (var g in groups)
        {
            var first = g.First();
            var aps = g.Where(o => !o.IsCell && o.Type.Equals("WIFI", StringComparison.OrdinalIgnoreCase))
                .Select(o => new Dictionary<string, object?>
                {
                    ["macAddress"] = NormMac(o.Mac),
                    ["ssid"] = o.Ssid,
                    ["signalStrength"] = o.Rssi
                }).ToList();

            var bts = g.Where(o => o.Type.Equals("BLE", StringComparison.OrdinalIgnoreCase))
                .Select(o => new Dictionary<string, object?>
                {
                    ["macAddress"] = NormMac(o.Mac),
                    ["name"] = o.Ssid,
                    ["signalStrength"] = o.Rssi
                }).ToList();

            var cells = g.Where(o => o.IsCell)
                .Select(o => new Dictionary<string, object?>
                {
                    ["radioType"] = o.Type.ToLowerInvariant(),
                    ["mcc"] = ParseCellKey(o.Mac)?.Mcc.ToString(CultureInfo.InvariantCulture) ?? "",
                    ["mnc"] = ParseCellKey(o.Mac)?.Mnc.ToString(CultureInfo.InvariantCulture) ?? "",
                    ["lac"] = ParseCellKey(o.Mac)?.Lac.ToString(CultureInfo.InvariantCulture) ?? "",
                    ["cellId"] = ParseCellKey(o.Mac)?.CellId.ToString(CultureInfo.InvariantCulture) ?? "",
                    ["signalStrength"] = o.Rssi
                }).ToList();

            if (aps.Count == 0 && bts.Count == 0 && cells.Count == 0) continue;

            var acc = Math.Min(first.Acc ?? 15.0, 250.0);
            var alt = Math.Min(first.Alt ?? 0.0, 1000.0);
            var ts = (first.Time ?? DateTimeOffset.UtcNow).ToUnixTimeMilliseconds();

            items.Add(new Dictionary<string, object?>
            {
                ["timestamp"] = ts,
                ["position"] = new Dictionary<string, object?>
                {
                    ["latitude"] = g.Key.Lat,
                    ["longitude"] = g.Key.Lon,
                    ["accuracy"] = acc,
                    ["altitude"] = alt,
                    ["speed"] = 0.0,
                    ["heading"] = 0.0
                },
                ["wifiAccessPoints"] = aps,
                ["bluetoothBeacons"] = bts,
                ["cellTowers"] = cells
            });
        }

        return JsonSerializer.Serialize(new Dictionary<string, object?> { ["items"] = items });
    }

    public static string BuildThugs(IEnumerable<Observation> obs)
    {
        var list = obs.Where(o => o.HasGps && !o.IsCell)
            .Select(o => new Dictionary<string, object?>
            {
                ["bssid"] = NormMac(o.Mac),
                ["ssid"] = Trunc(o.Ssid, 32),
                ["enc"] = o.AuthMode,
                ["rssi"] = Math.Clamp(o.Rssi, -120, -10),
                ["ch"] = o.Channel,
                ["freq"] = o.Frequency,
                ["lat"] = o.Lat,
                ["lon"] = o.Lon,
                ["alt"] = o.Alt ?? 0.0,
                ["ts"] = IsoTime(o.Time)
            }).ToList();

        return JsonSerializer.Serialize(new Dictionary<string, object?> { ["observations"] = list });
    }

    public static string BuildWdm(IEnumerable<Observation> obs, string deviceId)
    {
        var list = obs.Where(o => o.HasGps && !o.IsCell)
            .Select(o => new Dictionary<string, object?>
            {
                ["bssid"] = NormMac(o.Mac),
                ["ssid"] = string.IsNullOrEmpty(o.Ssid) ? "<hidden>" : Trunc(o.Ssid, 64),
                ["rssi"] = Math.Clamp(o.Rssi, -120, 0),
                ["ch"] = o.Channel,
                ["enc"] = o.AuthMode,
                ["lat"] = o.Lat,
                ["lon"] = o.Lon,
                ["alt"] = o.Alt ?? 0.0,
                ["ts"] = IsoTime(o.Time)
            }).ToList();

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["device_id"] = deviceId,
            ["records"] = list
        });
    }

    public static string BuildWdcc(IEnumerable<Observation> obs)
    {
        var list = obs.Where(o => o.HasGps)
            .Select(o => new Dictionary<string, object?>
            {
                ["mac"] = NormMac(o.Mac),
                ["type"] = o.Type.Equals("BLE", StringComparison.OrdinalIgnoreCase) ? "bt"
                    : o.IsCell ? "gps" : "wifi",
                ["ssid"] = o.Ssid,
                ["auth"] = o.AuthMode,
                ["channel"] = o.Channel,
                ["rssi"] = o.Rssi,
                ["lat"] = o.Lat,
                ["lng"] = o.Lon,
                ["seen"] = FormatTime(o.Time)
            }).ToList();

        return JsonSerializer.Serialize(list);
    }

    public static string BuildWardriftJson(IEnumerable<Observation> obs, string idempotencyKey, long sequenceNo)
    {
        var items = obs.Where(o => o.HasGps)
            .Select(o => new Dictionary<string, object?>
            {
                ["ts"] = IsoTime(o.Time),
                ["lat"] = o.Lat,
                ["lon"] = o.Lon,
                ["kind"] = o.Type.Equals("WIFI", StringComparison.OrdinalIgnoreCase) ? "wifi"
                    : o.Type.Equals("BLE", StringComparison.OrdinalIgnoreCase) ? "bluetooth"
                    : o.IsCell ? "cellular" : "other",
                ["bssid"] = NormMac(o.Mac).ToLowerInvariant(),
                ["source_ts"] = IsoTime(o.Time),
                ["rssi"] = o.Rssi,
                ["ssid"] = o.Ssid
            }).ToList();

        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["idempotency_key"] = idempotencyKey,
            ["sequence_no"] = sequenceNo,
            ["device_ts"] = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            ["signature"] = "",
            ["items"] = items
        });
    }

    // ------------------------------------------------------------- Helfer

    public static string Esc(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return '"' + s.Replace("\"", "\"\"") + '"';
        return s;
    }

    public static string Num(double? v) =>
        v.HasValue ? v.Value.ToString("0.######", CultureInfo.InvariantCulture) : "";

    public static string FormatTime(DateTimeOffset? t) =>
        (t ?? DateTimeOffset.UnixEpoch).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static string IsoTime(DateTimeOffset? t) =>
        (t ?? DateTimeOffset.UtcNow).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    public static string Trunc(string s, int max) =>
        string.IsNullOrEmpty(s) ? s : (s.Length <= max ? s : s[..max]);

    /// <summary>MAC in AA:BB:CC:DD:EE:FF (gross) normalisieren.</summary>
    public static string NormMac(string mac)
    {
        var m = (mac ?? "").Trim();
        if (m.Length == 0) return "";
        var hex = new string(m.Where(c => Uri.IsHexDigit(c)).ToArray());
        if (hex.Length != 12) return m.ToUpperInvariant();
        return string.Join(':', Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2).ToUpperInvariant()));
    }

    private static string AuthToV1(string auth)
    {
        if (string.IsNullOrEmpty(auth)) return "WPA2PSK";
        var a = auth.ToUpperInvariant();
        if (a.Contains("WPA3")) return "WPA3PSK";
        if (a.Contains("WPA2") && a.Contains("EAP")) return "WPA2EAP";
        if (a.Contains("WPA2")) return "WPA2PSK";
        if (a.Contains("WPA")) return "WPAPSK";
        if (a.Contains("WEP")) return "WEP";
        if (a.Contains("OPEN")) return "OPEN";
        return "WPA2PSK";
    }

    public sealed class CellKey
    {
        public int Mcc { get; init; }
        public int Mnc { get; init; }
        public long Lac { get; init; }
        public long CellId { get; init; }
        public int Sid { get; init; }
        public int Nid { get; init; }
        public int Bid { get; init; }
    }

    /// <summary>Wigle-Zellenschluessel "MCCMNC_LAC_CellID" bzw. CDMA "System_Network_BaseStation".</summary>
    public static CellKey? ParseCellKey(string mac)
    {
        var m = (mac ?? "").Trim();
        if (m.Length == 0) return null;
        var parts = m.Split('_');
        if (parts.Length >= 3 && parts[0].Length >= 5 &&
            int.TryParse(parts[0], out var mccmnc) &&
            long.TryParse(parts[1], out var lac) &&
            long.TryParse(parts[2], out var cid))
        {
            var s = parts[0];
            var mcc = int.Parse(s[..3]);
            var mnc = int.Parse(s[3..]);
            return new CellKey { Mcc = mcc, Mnc = mnc, Lac = lac, CellId = cid };
        }
        if (parts.Length >= 3 &&
            int.TryParse(parts[0], out var sid) &&
            int.TryParse(parts[1], out var nid) &&
            int.TryParse(parts[2], out var bid))
        {
            return new CellKey { Sid = sid, Nid = nid, Bid = bid };
        }
        return null;
    }
}
