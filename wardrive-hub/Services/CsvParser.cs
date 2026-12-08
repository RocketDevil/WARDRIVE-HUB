using System.Globalization;
using System.Text;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>An observation read from the CSV (normalized).</summary>
public sealed class Observation
{
    public string Mac { get; set; } = "";
    public string Ssid { get; set; } = "";
    public string AuthMode { get; set; } = "";
    public string Type { get; set; } = "WIFI";
    public string MfgrId { get; set; } = "";
    public string Rcoi { get; set; } = "";
    public string Vendor { get; set; } = "";
    public string Uci { get; set; } = "";
    public string Address { get; set; } = "";
    public string RadioMode { get; set; } = "";
    public int Channel { get; set; }
    public int Frequency { get; set; }
    public int Rssi { get; set; } = -100;
    public int Noise { get; set; }
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    public double? Alt { get; set; }
    public double? Acc { get; set; }
    public DateTimeOffset? Time { get; set; }

    public bool HasGps => Lat.HasValue && Lon.HasValue;

    public bool IsCell =>
        Type.Equals("GSM", StringComparison.OrdinalIgnoreCase) ||
        Type.Equals("LTE", StringComparison.OrdinalIgnoreCase) ||
        Type.Equals("WCDMA", StringComparison.OrdinalIgnoreCase) ||
        Type.Equals("CDMA", StringComparison.OrdinalIgnoreCase) ||
        Type.Equals("NR", StringComparison.OrdinalIgnoreCase) ||
        Type.Equals("UMTS", StringComparison.OrdinalIgnoreCase);
}

public enum SourceFormat
{
    Unknown,
    Wigle16,
    Wigle1,
    Generic,
    /// <summary>One JSON object per line (.jsonl / .ndjson), read by <see cref="JsonlReader"/>.</summary>
    Jsonl
}

public sealed class ParsedCsv
{
    public SourceFormat Format { get; set; } = SourceFormat.Unknown;
    public List<Observation> Observations { get; set; } = new();
    public string[] Header { get; set; } = Array.Empty<string>();
    public string Note { get; set; } = "";
    public int TotalRows { get; set; }
}

/// <summary>
/// Reads wardrive CSVs and detects the format:
///  - WiGLE 1.6  (Pre-Header "WigleWifi-1.6,..." + Header "MAC,SSID,AuthMode,...")
///  - WiGLE v1   (Header "WigleFi,TestDate,Time,SSID,BSSID,...")
///  - generic    (header with latitude/longitude etc.)
/// </summary>
public static class CsvParser
{
    public static ParsedCsv Parse(string text)
    {
        var result = new ParsedCsv();
        var lines = text.Split('\n');
        var idx = 0;

        // Skip BOM + empty lines at the beginning.
        while (idx < lines.Length && string.IsNullOrWhiteSpace(lines[idx])) idx++;
        if (idx >= lines.Length) { result.Note = "leere Datei"; return result; }

        var first = lines[idx].Trim('\r', ' ', '﻿');
        if (first.StartsWith("WigleWifi", StringComparison.OrdinalIgnoreCase))
        {
            result.Format = SourceFormat.Wigle16;
            idx++;   // Pre-Header
            while (idx < lines.Length && string.IsNullOrWhiteSpace(lines[idx])) idx++;
            if (idx < lines.Length)
            {
                result.Header = SplitLine(lines[idx]).ToArray();
                idx++;
            }
            ReadRows(lines, idx, result, SourceFormat.Wigle16);
            return result;
        }

        if (first.StartsWith("WigleFi", StringComparison.OrdinalIgnoreCase) ||
            first.StartsWith("WigleFi,", StringComparison.OrdinalIgnoreCase))
        {
            result.Format = SourceFormat.Wigle1;
            result.Header = SplitLine(lines[idx]).ToArray();
            ReadRows(lines, idx + 1, result, SourceFormat.Wigle1);
            return result;
        }

        // Generic: look for the header in the first 5 lines.
        var headerIdx = -1;
        for (var i = idx; i < Math.Min(idx + 5, lines.Length); i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) continue;
            var cols = SplitLine(lines[i]);
            if (cols.Count < 2) continue;
            var map = BuildMap(cols);
            if (map.Lat >= 0 && map.Lon >= 0) { headerIdx = i; result.Header = cols.ToArray(); break; }
        }

        if (headerIdx < 0)
        {
            result.Note = "kein erkennbarer Header (Latitude/Longitude fehlt)";
            return result;
        }

        result.Format = SourceFormat.Generic;
        ReadRows(lines, headerIdx + 1, result, SourceFormat.Generic);
        return result;
    }

    private static void ReadRows(string[] lines, int start, ParsedCsv result, SourceFormat format)
    {
        var map = BuildMap(result.Header);
        var count = 0;

        for (var i = start; i < lines.Length; i++)
        {
            var line = lines[i].Trim('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith("WigleWifi", StringComparison.OrdinalIgnoreCase)) continue;

            var cols = SplitLine(line);
            count++;

            var obs = new Observation();
            obs.Mac = Get(cols, map.Mac);
            obs.Ssid = Get(cols, map.Ssid);
            obs.Channel = GetInt(cols, map.Channel);
            obs.Frequency = GetInt(cols, map.Freq);
            obs.Rssi = GetInt(cols, map.Rssi, -100);
            obs.Noise = GetInt(cols, map.Noise, 0);
            obs.Lat = GetDouble(cols, map.Lat);
            obs.Lon = GetDouble(cols, map.Lon);
            obs.Alt = GetDouble(cols, map.Alt);
            obs.Acc = GetDouble(cols, map.Acc);
            obs.MfgrId = Get(cols, map.Mfgr);
            obs.Rcoi = Get(cols, map.Rcoi);
            obs.Vendor = Get(cols, map.Vendor);
            obs.Uci = Get(cols, map.Uci);
            obs.Address = Get(cols, map.Address);
            obs.RadioMode = Get(cols, map.RadioMode);
            obs.Time = ReadTime(cols, map);

            if (format == SourceFormat.Wigle1)
            {
                // v1: column "Type" holds the encryption, "RadioMode" the radio standard.
                var enc = Get(cols, map.Type);
                obs.AuthMode = NormalizeAuth(enc);
                obs.Type = NormalizeType(Get(cols, map.RadioMode), obs.Ssid);
            }
            else
            {
                obs.AuthMode = Get(cols, map.Auth);
                obs.Type = NormalizeType(Get(cols, map.Type), obs.Ssid);
            }

            if (obs.Frequency == 0 && obs.Channel > 0)
                obs.Frequency = ChannelToMhz(obs.Channel);

            if (obs.HasGps)
            {
                if (obs.Lat is < -90 or > 90 || obs.Lon is < -180 or > 180)
                {
                    obs.Lat = null;
                    obs.Lon = null;
                }
            }

            result.Observations.Add(obs);
        }

        result.TotalRows = count;
    }

    // ---------------------------------------------------------------- Columns

    private sealed class ColMap
    {
        public int Mac = -1, Ssid = -1, Auth = -1, Type = -1, Lat = -1, Lon = -1, Alt = -1, Acc = -1;
        public int Channel = -1, Freq = -1, Rssi = -1, Noise = -1, Time = -1, Date = -1, TimeOfDay = -1;
        public int Mfgr = -1, Rcoi = -1, Vendor = -1, Uci = -1, Address = -1, RadioMode = -1;
    }

    private static readonly (string[] Names, int Kind)[] _aliases = BuildAliases();

    private const int KMac = 0, KSsid = 1, KAuth = 2, KType = 3, KLat = 4, KLon = 5, KAlt = 6,
                      KAcc = 7, KChannel = 8, KFreq = 9, KRssi = 10, KNoise = 11, KTime = 12,
                      KDate = 13, KTimeOfDay = 14, KMfgr = 15, KRcoi = 16, KVendor = 17,
                      KUci = 18, KAddress = 19, KRadioMode = 20;

    private static (string[] Names, int Kind)[] BuildAliases() => new[]
    {
        (new[]{"mac","macaddress","mac_address","bssid","bssidaddress","bssid_address","networkid","network_id","key"}, KMac),
        (new[]{"ssid","name","networkname","wificontroller","wireless_name"}, KSsid),
        (new[]{"authmode","auth_mode","encryption","enc","auth","security","cipher"}, KAuth),
        (new[]{"type","networktype","radio_type","observationtype"}, KType),
        (new[]{"latitude","lat","currentlatitude","wiglelat","gpslatitude","gps_lat","latitude_dd","y","latitude_deg","lat_dd"}, KLat),
        (new[]{"longitude","lon","lng","long","currentlongitude","wiglon","gpslongitude","gps_lon","x","longitude_deg","lon_dd"}, KLon),
        (new[]{"altitude","alt","altitudemeters","altmeters","altitude_meters","elevation"}, KAlt),
        (new[]{"accuracy","accuracymeters","accuracy_meters","hacc","gpsaccuracy","horizontalaccuracy"}, KAcc),
        (new[]{"channel","chan","channelnumber"}, KChannel),
        (new[]{"frequency","freq","frequency_mhz","freqmhz"}, KFreq),
        (new[]{"rssi","signal","signalstrength","level","dbm","rssi_dbm"}, KRssi),
        (new[]{"noise","noiselevel"}, KNoise),
        (new[]{"firstseen","timestamp","datetime","observedat","observed_at","timeutc","seentime","datetimeutc"}, KTime),
        (new[]{"testdate","date","day","utcdate"}, KDate),
        (new[]{"time","timeofday","clock","localtime"}, KTimeOfDay),
        (new[]{"mfgrid","manufacturer","vendor","oem","mfrid","manufacturername"}, KMfgr),
        (new[]{"rcois","rcoi"}, KRcoi),
        (new[]{"vendorinfo","vendorinfo2"}, KVendor),
        (new[]{"uci"}, KUci),
        (new[]{"address","macaddressraw","stationaddress"}, KAddress),
        (new[]{"radiomode","radio_mode","wifiradio"}, KRadioMode)
    };

    private static ColMap BuildMap(IReadOnlyList<string> cols)
    {
        var map = new ColMap();
        var used = new HashSet<int>();

        for (var kind = 0; kind <= KRadioMode; kind++)
        {
            var names = _aliases.First(a => a.Kind == kind).Names;
            for (var c = 0; c < cols.Count; c++)
            {
                if (used.Contains(c)) continue;
                var name = Normalize(cols[c]);
                if (name.Length == 0) continue;
                if (!names.Contains(name)) continue;

                used.Add(c);
                switch (kind)
                {
                    case KMac: map.Mac = c; break;
                    case KSsid: map.Ssid = c; break;
                    case KAuth: map.Auth = c; break;
                    case KType: map.Type = c; break;
                    case KLat: map.Lat = c; break;
                    case KLon: map.Lon = c; break;
                    case KAlt: map.Alt = c; break;
                    case KAcc: map.Acc = c; break;
                    case KChannel: map.Channel = c; break;
                    case KFreq: map.Freq = c; break;
                    case KRssi: map.Rssi = c; break;
                    case KNoise: map.Noise = c; break;
                    case KTime: map.Time = c; break;
                    case KDate: map.Date = c; break;
                    case KTimeOfDay: map.TimeOfDay = c; break;
                    case KMfgr: map.Mfgr = c; break;
                    case KRcoi: map.Rcoi = c; break;
                    case KVendor: map.Vendor = c; break;
                    case KUci: map.Uci = c; break;
                    case KAddress: map.Address = c; break;
                    case KRadioMode: map.RadioMode = c; break;
                }
                break;
            }
        }
        return map;
    }

    private static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.Trim().Trim('﻿'))
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    // ---------------------------------------------------------------- Values

    private static string Get(IReadOnlyList<string> cols, int idx) =>
        idx >= 0 && idx < cols.Count ? cols[idx].Trim() : "";

    private static int GetInt(IReadOnlyList<string> cols, int idx, int fallback = 0)
    {
        var s = Get(cols, idx);
        if (s.Length == 0) return fallback;
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) return i;
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return (int)Math.Round(d);
        return fallback;
    }

    private static double? GetDouble(IReadOnlyList<string> cols, int idx)
    {
        var s = Get(cols, idx);
        if (s.Length == 0) return null;
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return d;
        return null;
    }

    private static DateTimeOffset? ReadTime(IReadOnlyList<string> cols, ColMap map)
    {
        if (map.Time >= 0)
        {
            var t = ParseTime(Get(cols, map.Time));
            if (t.HasValue) return t;
        }
        if (map.Date >= 0)
        {
            var date = Get(cols, map.Date);
            var time = map.TimeOfDay >= 0 ? Get(cols, map.TimeOfDay) : "00:00:00";
            if (date.Length > 0)
            {
                var combined = date + " " + time;
                var t = ParseTime(combined);
                if (t.HasValue) return t;
                t = ParseTime(date);
                if (t.HasValue) return t;
            }
        }
        return null;
    }

    private static readonly string[] _timeFormats =
    {
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ssZ",
        "yyyy-MM-dd HH:mm:ssZ", "yyyy-MM-dd HH:mm", "yyyy/MM/dd HH:mm:ss",
        "MM/dd/yyyy HH:mm:ss", "dd.MM.yyyy HH:mm:ss", "yyyy-MM-dd"
    };

    public static DateTimeOffset? ParseTime(string s)
    {
        s = s.Trim();
        if (s.Length == 0) return null;

        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
        {
            if (num > 1_000_000_000_000d) return DateTimeOffset.FromUnixTimeMilliseconds((long)num);
            if (num > 1_000_000_000d) return DateTimeOffset.FromUnixTimeSeconds((long)num);
        }

        foreach (var f in _timeFormats)
        {
            if (DateTimeOffset.TryParseExact(s, f, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
                return dto;
        }
        return null;
    }

    public static string NormalizeAuth(string raw)
    {
        var v = raw.Trim();
        if (v.Length == 0) return "[WPA2-PSK-CCMP][ESS]";
        if (v.StartsWith('[')) return v;

        var u = v.ToUpperInvariant().Replace("-", "_").Replace(" ", "_");
        return u switch
        {
            "WPA2PSK" or "WPA2" or "WPA2PSKCCMP" => "[WPA2-PSK-CCMP][ESS]",
            "WPA2EAP" or "WPA2ENTERPRISE" => "[WPA2-EAP-CCMP][ESS]",
            "WPA3PSK" or "WPA3" or "SAE" => "[WPA3-PSK-SAE][ESS]",
            "WPA3EAP" or "WPA3ENTERPRISE" => "[WPA3-EAP-SHA256][ESS]",
            "WPAPSK" or "WPA" => "[WPA-PSK][ESS]",
            "WPAEAP" or "WPAENTERPRISE" => "[WPA-EAP][ESS]",
            "WEP" => "[WEP]",
            "OPEN" or "NONE" or "OWE" => "[OPEN]",
            _ => "[UNKNOWN]"
        };
    }

    public static string NormalizeType(string raw, string ssid)
    {
        var v = raw.Trim().ToUpperInvariant();
        if (v.Contains("BLE")) return "BLE";
        if (v.Contains("BT")) return "BLE";
        if (v is "GSM" or "GPRS" or "UMTS") return v;
        if (v is "WCDMA" or "HSDPA" or "HSUPA") return "WCDMA";
        if (v is "CDMA" or "1X") return "CDMA";
        if (v is "LTE" or "EUTRAN" or "4G") return "LTE";
        if (v is "NR" or "5G" or "NR_5G") return "NR";
        if (v is "WIFI" or "WLAN" or "80211" or "" ) return "WIFI";
        if (v.StartsWith("WIFI")) return "WIFI";
        return "WIFI";
    }

    public static int ChannelToMhz(int ch)
    {
        if (ch is >= 1 and <= 13) return 2407 + ch * 5;
        if (ch == 14) return 2484;
        if (ch is >= 32 and <= 165) return 5000 + ch * 5;
        return 0;
    }

    /// <summary>Splits a CSV line into columns (respects quotes).</summary>
    public static List<string> SplitLine(string line)
    {
        var res = new List<string>();
        var cur = new StringBuilder();
        var inQuote = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (inQuote)
            {
                if (ch == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                    else inQuote = false;
                }
                else cur.Append(ch);
            }
            else
            {
                if (ch == '"') inQuote = true;
                else if (ch == ',') { res.Add(cur.ToString()); cur.Clear(); }
                else if (ch != '\r') cur.Append(ch);
            }
        }
        res.Add(cur.ToString());
        return res;
    }
}
