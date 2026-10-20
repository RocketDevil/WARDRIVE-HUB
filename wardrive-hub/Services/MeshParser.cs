using System.Globalization;
using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Liest Mesh-Knoten aus den gaengigen JSON-Formaten:
///  - MeshCore Kontakte:  { "&lt;pubkey&gt;": { public_key, type, adv_name, last_advert, adv_lat, adv_lon } }
///  - Meshtastic NodeInfo: { "user": { "id": "!abcd1234" }, "position": { "latitudeI": .. }, "snr": .. }
///  - map.meshcore.io:    [ { "public_key": .., "type": 2, "adv_name": .., "adv_lat": .. } ]
///  - Offline-Ping-Log:   { "pings": [ { "type": "DISC", "lat": .., "lon": .., "public_key": .. } ] }
/// </summary>
public static class MeshParser
{
    private static readonly Dictionary<int, string> MeshCoreTypes = new()
    {
        [1] = "COMPANION",
        [2] = "REPEATER",
        [3] = "ROOM_SERVER",
        [4] = "SENSOR"
    };

    private static readonly Dictionary<string, string> MeshtasticRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ROUTER"] = "REPEATER",
        ["ROUTER_LATE"] = "REPEATER",
        ["ROUTER_CLIENT"] = "REPEATER",
        ["REPEATER"] = "REPEATER",
        ["CLIENT"] = "COMPANION",
        ["CLIENT_MUTE"] = "COMPANION",
        ["CLIENT_HIDDEN"] = "COMPANION",
        ["TRACKER"] = "COMPANION",
        ["TAK"] = "COMPANION",
        ["TAK_TRACKER"] = "COMPANION",
        ["SENSOR"] = "SENSOR",
        ["LOST_AND_FOUND"] = "SENSOR"
    };

    public static List<MeshNode> ParseJson(string json)
    {
        var list = new List<MeshNode>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Meshtastic /json/nodes
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("nodes", out var nodes) &&
            nodes.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in nodes.EnumerateObject())
            {
                var n = FromMeshtastic(p.Value);
                if (n is not null) list.Add(n);
            }
            return list;
        }

        // Offline-Ping-Log
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("pings", out var pings) &&
            pings.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in pings.EnumerateArray())
            {
                var n = FromPing(el);
                if (n is not null) list.Add(n);
            }
            return list;
        }

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in root.EnumerateArray())
            {
                var n = FromGeneric(el);
                if (n is not null) list.Add(n);
            }
            return list;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            // MeshCore-Kontaktliste: Schluessel = Public Key
            foreach (var p in root.EnumerateObject())
            {
                if (p.Value.ValueKind != JsonValueKind.Object) continue;
                var n = FromMeshCoreContact(p.Value);
                if (n is null && p.Value.TryGetProperty("user", out _))
                {
                    n = FromMeshtastic(p.Value);
                }
                if (n is not null) list.Add(n);
            }
        }

        return list;
    }

    private static MeshNode? FromGeneric(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        if (el.TryGetProperty("user", out _)) return FromMeshtastic(el);
        if (el.TryGetProperty("public_key", out _) || el.TryGetProperty("adv_name", out _)) return FromMeshCoreContact(el);
        return FromPing(el);
    }

    private static MeshNode? FromMeshCoreContact(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;

        var pub = AdsbParser.GetString(el, "public_key", "publicKey", "pubkey", "pub");
        if (pub is null) return null;
        pub = pub.Trim().ToLowerInvariant();
        if (pub.Length < 16) return null;

        var typeRaw = AdsbParser.GetDouble(el, "type", "node_type", "kind");
        var nodeType = typeRaw.HasValue && MeshCoreTypes.TryGetValue((int)typeRaw.Value, out var t)
            ? t
            : "REPEATER";

        double? lat = AdsbParser.GetDouble(el, "adv_lat", "lat", "latitude");
        double? lon = AdsbParser.GetDouble(el, "adv_lon", "lon", "longitude");
        // int32 * 1e6 Fixpunkte
        if (lat.HasValue && Math.Abs(lat.Value) > 180) lat /= 1e6;
        if (lon.HasValue && Math.Abs(lon.Value) > 180) lon /= 1e6;
        if (lat is < -90 or > 90) lat = null;
        if (lon is < -180 or > 180) lon = null;
        if (lat is not null && lon is not null && Math.Abs(lat.Value) < 1e-6 && Math.Abs(lon.Value) < 1e-6)
        {
            lat = null; lon = null;   // Null Island = kein Fix
        }

        var last = AdsbParser.GetDouble(el, "last_advert", "last_seen", "last_heard", "lastmod", "lastHeard");

        return new MeshNode
        {
            NodeId = pub[..16],
            NodeType = nodeType,
            Name = (AdsbParser.GetString(el, "adv_name", "name", "display_name") ?? pub[..16]).Trim()[..Math.Min(64, (AdsbParser.GetString(el, "adv_name", "name", "display_name") ?? pub[..16]).Trim().Length)],
            Lat = lat,
            Lon = lon,
            Rssi = AdsbParser.GetDouble(el, "rssi", "snr"),
            FirstSeen = last.HasValue ? DateTimeOffset.FromUnixTimeSeconds((long)last.Value) : null,
            Network = "meshcore",
            Type = "MESHCORE",
            PublicKey = pub.Length == 64 ? pub : ""
        };
    }

    private static MeshNode? FromMeshtastic(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        var user = el.TryGetProperty("user", out var u) ? u : default;
        var pos = el.TryGetProperty("position", out var p) ? p : default;

        var id = user.ValueKind == JsonValueKind.Object
            ? (AdsbParser.GetString(user, "id", "Id") ?? "")
            : (AdsbParser.GetString(el, "id", "node_id") ?? "");
        id = id.TrimStart('!').ToLowerInvariant();
        if (id.Length < 8) return null;

        double? lat = null, lon = null;
        if (pos.ValueKind == JsonValueKind.Object)
        {
            var latI = AdsbParser.GetDouble(pos, "latitudeI");
            var lonI = AdsbParser.GetDouble(pos, "longitudeI");
            if (latI.HasValue) lat = latI.Value / 1e7;
            if (lonI.HasValue) lon = lonI.Value / 1e7;
            lat ??= AdsbParser.GetDouble(pos, "latitude");
            lon ??= AdsbParser.GetDouble(pos, "longitude");
        }
        if (lat is not null && lon is not null && Math.Abs(lat.Value) < 1e-6 && Math.Abs(lon.Value) < 1e-6)
        {
            lat = null; lon = null;
        }

        var role = user.ValueKind == JsonValueKind.Object
            ? (AdsbParser.GetString(user, "role") ?? "CLIENT")
            : "CLIENT";
        var nodeType = MeshtasticRoles.TryGetValue(role, out var mt) ? mt : "COMPANION";

        var name = user.ValueKind == JsonValueKind.Object
            ? (AdsbParser.GetString(user, "longName", "shortName") ?? id)
            : id;

        var last = AdsbParser.GetDouble(el, "lastHeard", "last_heard");

        return new MeshNode
        {
            NodeId = id[..Math.Min(16, id.Length)],
            NodeType = nodeType,
            Name = name.Trim(),
            Lat = lat,
            Lon = lon,
            Rssi = AdsbParser.GetDouble(el, "snr"),
            FirstSeen = last.HasValue ? DateTimeOffset.FromUnixTimeSeconds((long)last.Value) : null,
            Network = "meshtastic",
            Type = "MESHCORE"
        };
    }

    private static MeshNode? FromPing(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        var pub = (AdsbParser.GetString(el, "public_key", "publicKey") ?? "").Trim().ToLowerInvariant();
        if (pub.Length < 8) return null;

        var lat = AdsbParser.GetDouble(el, "lat", "latitude");
        var lon = AdsbParser.GetDouble(el, "lon", "longitude");
        if (lat is not null && lon is not null && Math.Abs(lat.Value) < 1e-6 && Math.Abs(lon.Value) < 1e-6)
        {
            lat = null; lon = null;
        }

        var type = (AdsbParser.GetString(el, "node_type", "type") ?? "REPEATER").ToUpperInvariant();
        var nodeType = type switch
        {
            "ROOM" or "ROOM_SERVER" => "ROOM_SERVER",
            "SENSOR" => "SENSOR",
            "COMPANION" or "CLIENT" => "COMPANION",
            _ => "REPEATER"
        };

        var ts = AdsbParser.GetDouble(el, "timestamp");

        return new MeshNode
        {
            NodeId = pub[..Math.Min(16, pub.Length)],
            NodeType = nodeType,
            Name = (AdsbParser.GetString(el, "name", "adv_name") ?? pub[..8]),
            Lat = lat,
            Lon = lon,
            Rssi = AdsbParser.GetDouble(el, "local_snr", "snr", "rssi"),
            FirstSeen = ts.HasValue ? DateTimeOffset.FromUnixTimeSeconds((long)ts.Value) : null,
            Network = "meshcore",
            Type = "MESHCORE",
            PublicKey = pub.Length == 64 ? pub : ""
        };
    }

    /// <summary>Textausgabe einer MeshCore-Konsole (JSON-Zeilen oder "pubkey:name:snr").</summary>
    public static List<MeshNode> ParseText(string text, string protocol = "auto")
    {
        var list = new List<MeshNode>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length < 8) continue;

            if (line.StartsWith("{"))
            {
                try
                {
                    list.AddRange(ParseJson(line));
                    continue;
                }
                catch { }
            }

            // "910E4F:1751035824:-24"  (Repeater-Nachbarliste)
            var m = System.Text.RegularExpressions.Regex.Match(line,
                @"^([0-9A-Fa-f]{6,16})[:|](\d{9,12})[:|](-?\d+(?:\.\d+)?)");
            if (m.Success)
            {
                list.Add(new MeshNode
                {
                    NodeId = m.Groups[1].Value.ToLowerInvariant(),
                    NodeType = "REPEATER",
                    Name = m.Groups[1].Value.ToUpperInvariant(),
                    Rssi = double.TryParse(m.Groups[3].Value, NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var snr) ? snr : null,
                    FirstSeen = DateTimeOffset.FromUnixTimeSeconds(long.Parse(m.Groups[2].Value)),
                    Network = "meshcore",
                    Type = "MESHCORE"
                });
            }
        }
        return list;
    }
}
