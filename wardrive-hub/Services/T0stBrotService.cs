using System.Globalization;
using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Liest die oeffentlichen APIs von t0stbrot.net:
///   GET /api/public/cells/info/lte?mcc=&amp;mnc=&amp;cid=            -&gt; Turm + Provider
///   GET /api/public/cells/measurements/query.geojsonl?mcc=&amp;mnc=    -&gt; NDGeoJSON der Zellmessungen
///
/// Beitragen ist dort nur ueber das Webformular moeglich, deshalb ist das
/// hier eine reine Lese-Anbindung (Zell-Info und Kartenlayer).
/// </summary>
public sealed class T0stBrotService
{
    public const string Base = "https://t0stbrot.net";
    public const string Docs = "https://docs.t0stbrot.net/";

    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AutomaticDecompression = System.Net.DecompressionMethods.All
    })
    {
        Timeout = TimeSpan.FromSeconds(90)
    };

    public sealed class Measurement
    {
        public double Lat { get; set; }
        public double Lon { get; set; }
        public int Mcc { get; set; }
        public int Mnc { get; set; }
        public long Cid { get; set; }
        public long Lac { get; set; }
        public int Pci { get; set; }
        public int Arfcn { get; set; }
        public int Standard { get; set; }
        public int Dbm { get; set; }
        public bool Mapped { get; set; }
        public string Color { get; set; } = "#ffb300";
    }

    /// <summary>Turm-/Provider-Info fuer eine LTE-Zelle.</summary>
    public async Task<object?> GetCellInfoAsync(int mcc, int mnc, long cid, CancellationToken ct = default)
    {
        var url = $"{Base}/api/public/cells/info/lte?mcc={mcc}&mnc={mnc}&cid={cid}";
        try
        {
            using var resp = await Http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;
            var body = await resp.Content.ReadAsStringAsync(ct);
            return JsonDocument.Parse(body).RootElement.Clone();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("t0stbrot info failed: " + ex.Message);
            return null;
        }
    }

    /// <summary>Alle Zellmessungen (NDGeoJSON) - optional auf ein PLMN gefiltert.</summary>
    public async Task<List<Measurement>> GetMeasurementsAsync(int? mcc, int? mnc, int limit, CancellationToken ct = default)
    {
        var list = new List<Measurement>();
        var url = $"{Base}/api/public/cells/measurements/query.geojsonl";
        var q = new List<string>();
        if (mcc.HasValue) q.Add("mcc=" + mcc.Value);
        if (mnc.HasValue) q.Add("mnc=" + mnc.Value);
        if (q.Count > 0) url += "?" + string.Join("&", q);

        try
        {
            using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode) return list;

            using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var reader = new StreamReader(stream);

            string? line;
            while ((line = await reader.ReadLineAsync(ct)) is not null && list.Count < limit)
            {
                if (line.Length < 10) continue;
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    var root = doc.RootElement;
                    var props = root.GetProperty("properties");
                    var geom = root.GetProperty("geometry");
                    var coords = geom.GetProperty("coordinates");

                    list.Add(new Measurement
                    {
                        Lon = coords[0].GetDouble(),
                        Lat = coords[1].GetDouble(),
                        Mcc = props.TryGetProperty("mcc", out var v1) ? v1.GetInt32() : 0,
                        Mnc = props.TryGetProperty("mnc", out var v2) ? v2.GetInt32() : 0,
                        Cid = props.TryGetProperty("cid", out var v3) ? v3.GetInt64() : 0,
                        Lac = props.TryGetProperty("lac", out var v4) ? v4.GetInt64() : 0,
                        Pci = props.TryGetProperty("pci", out var v5) ? v5.GetInt32() : 0,
                        Arfcn = props.TryGetProperty("arfcn", out var v6) ? v6.GetInt32() : 0,
                        Standard = props.TryGetProperty("standard", out var v7) ? v7.GetInt32() : 0,
                        Dbm = props.TryGetProperty("dbm", out var v8) ? v8.GetInt32() : 0,
                        Mapped = props.TryGetProperty("mapped", out var v9) &&
                                 v9.ValueKind == JsonValueKind.Number && v9.GetInt32() != 0,
                        Color = props.TryGetProperty("color", out var v10) ? v10.GetString() ?? "#ffb300" : "#ffb300"
                    });
                }
                catch (JsonException) { }
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("t0stbrot measurements failed: " + ex.Message);
        }

        return list;
    }

    /// <summary>
    /// Prueft mehrere Zellen gegen die Datenbank - "bekannt" heisst: die Zelle
    /// ist dort schon einem Turm zugeordnet. Bewusst gedrosselt, damit die
    /// fremde API nicht belastet wird.
    /// </summary>
    public async Task<List<CellStatus>> CheckCellsAsync(IEnumerable<(int Mcc, int Mnc, long Cid)> cells,
        CancellationToken ct = default)
    {
        var wanted = cells.Distinct().Take(60).ToList();
        var results = new List<CellStatus>();
        using var gate = new SemaphoreSlim(4);

        var tasks = wanted.Select(async c =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var info = await GetCellInfoAsync(c.Mcc, c.Mnc, c.Cid, ct);
                var known = info is not null;
                string provider = "-", label = "-", lat = "", lon = "";
                if (info is JsonElement el)
                {
                    if (el.TryGetProperty("provider", out var p) && p.TryGetProperty("name", out var pn))
                        provider = pn.GetString() ?? "-";
                    if (el.TryGetProperty("tower", out var t))
                    {
                        if (t.TryGetProperty("label", out var tl)) label = tl.GetString() ?? "-";
                        if (t.TryGetProperty("lat", out var tlat)) lat = tlat.ToString();
                        if (t.TryGetProperty("lon", out var tlon)) lon = tlon.ToString();
                    }
                }
                return new CellStatus
                {
                    Mcc = c.Mcc, Mnc = c.Mnc, Cid = c.Cid,
                    Known = known, Provider = provider, Tower = label, Lat = lat, Lon = lon
                };
            }
            catch
            {
                return new CellStatus { Mcc = c.Mcc, Mnc = c.Mnc, Cid = c.Cid, Known = false, Provider = "-" };
            }
            finally { gate.Release(); }
        });

        results.AddRange(await Task.WhenAll(tasks));
        return results.OrderBy(r => r.Mcc).ThenBy(r => r.Mnc).ThenBy(r => r.Cid).ToList();
    }

    public sealed class CellStatus
    {
        public int Mcc { get; set; }
        public int Mnc { get; set; }
        public long Cid { get; set; }
        public bool Known { get; set; }
        public string Provider { get; set; } = "-";
        public string Tower { get; set; } = "-";
        public string Lat { get; set; } = "";
        public string Lon { get; set; } = "";
    }

    /// <summary>LAC aus dem Wigle-Zellenschluessel ("MCCMNC_LAC_CellID").</summary>
    public static long? LacFrom(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var parts = key.Split('_');
        return parts.Length >= 2 && long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var lac)
            ? lac : null;
    }

    /// <summary>
    /// Zerlegt einen Wigle-Zellenschluessel ("MCCMNC_LAC_CellID") in die
    /// Bestandteile, die t0stbrot.net braucht.
    /// </summary>
    public static (int Mcc, int Mnc, long Cid)? ParseCellKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var parts = key.Split('_');
        if (parts.Length < 3) return null;
        if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var plmn)) return null;
        if (plmn.ToString().Length < 5) return null;
        if (!long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var cid)) return null;

        var s = plmn.ToString(CultureInfo.InvariantCulture);
        var mcc = int.Parse(s[..3], CultureInfo.InvariantCulture);
        var mnc = int.Parse(s[3..], CultureInfo.InvariantCulture);
        return (mcc, mnc, cid);
    }
}
