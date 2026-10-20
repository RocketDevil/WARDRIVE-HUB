using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Parity-Test gegen die Testvektoren von Muninn (Yggdrasil-AI-labs/adsb-to-wdgwars).
///
/// Die Fixtures liegen in tests\fixtures und bestehen aus je einer Eingabedatei
/// und der erwarteten dump1090-fa-Ausgabe (*.wdgwars.json). Der Test vergleicht
/// Feld fuer Feld: hex, flight, lat, lon, alt_baro, gs, track.
/// </summary>
public sealed class ParityTest
{
    private readonly string _dir;

    public ParityTest()
    {
        _dir = Path.Combine(AppPaths.Root, "tests", "fixtures");
    }

    public sealed class FixtureResult
    {
        public string Name { get; set; } = "";
        public bool Ok { get; set; }
        public int Expected { get; set; }
        public int Got { get; set; }
        public string Note { get; set; } = "";
        public List<string> Mismatches { get; set; } = new();
    }

    public List<FixtureResult> Run()
    {
        var results = new List<FixtureResult>();
        if (!Directory.Exists(_dir))
        {
            results.Add(new FixtureResult { Name = "fixtures", Ok = false, Note = "Ordner tests\\fixtures fehlt" });
            return results;
        }

        foreach (var expected in Directory.GetFiles(_dir, "*.wdgwars.json").OrderBy(f => f))
        {
            var name = Path.GetFileName(expected);
            var stem = name[..^".wdgwars.json".Length];

            // Eingabedatei: bevorzugt gleicher Name, sonst .gz-/Text-Variante
            var input = Path.Combine(_dir, stem);
            if (!File.Exists(input)) input = Path.Combine(_dir, stem + ".json.gz");
            if (!File.Exists(input)) input = Path.Combine(_dir, stem + ".gz");
            if (!File.Exists(input)) input = Path.Combine(_dir, stem + ".txt");
            if (!File.Exists(input)) input = Path.Combine(_dir, stem + ".json");
            if (!File.Exists(input))
            {
                results.Add(new FixtureResult { Name = stem, Ok = false, Note = "Eingabedatei fehlt" });
                continue;
            }

            var res = new FixtureResult { Name = stem };
            try
            {
                var text = ReadMaybeGzip(input);
                var parsed = AdsbParser.ParseAny(text);
                res.Got = parsed.Count;

                var exp = JsonDocument.Parse(File.ReadAllText(expected));
                var expAc = exp.RootElement.GetProperty("aircraft");
                res.Expected = expAc.GetArrayLength();

                var i = 0;
                foreach (var el in expAc.EnumerateArray())
                {
                    if (i >= parsed.Count) break;
                    Compare(el, parsed[i], res.Mismatches);
                    i++;
                }
                if (parsed.Count > res.Expected)
                    res.Mismatches.Add($"zu viele Datensaetze: {parsed.Count} statt {res.Expected}");

                res.Ok = res.Mismatches.Count == 0;
            }
            catch (Exception ex)
            {
                res.Ok = false;
                res.Note = ex.Message;
            }
            results.Add(res);
        }

        return results;
    }

    private static void Compare(JsonElement expected, AircraftRecord got, List<string> issues)
    {
        string E(string n) => expected.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";
        double? D(string n) => expected.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble() : null;

        var hex = E("hex").ToLowerInvariant();
        if (hex != got.Icao.ToLowerInvariant())
            issues.Add($"[{got.Icao}] hex: erwartet {hex}, bekommen {got.Icao}");

        var flight = E("flight");
        if (flight != got.Callsign)
            issues.Add($"[{got.Icao}] flight: erwartet '{flight}', bekommen '{got.Callsign}'");

        void Cmp(string name, double? exp, double? mine, double tol = 1e-6)
        {
            if (exp is null && mine is null) return;
            if (exp is null || mine is null)
            {
                issues.Add($"[{got.Icao}] {name}: erwartet {exp?.ToString() ?? "null"}, bekommen {mine?.ToString() ?? "null"}");
                return;
            }
            if (Math.Abs(exp.Value - mine.Value) > tol)
                issues.Add($"[{got.Icao}] {name}: erwartet {exp.Value}, bekommen {mine.Value}");
        }

        Cmp("lat", D("lat"), got.Lat);
        Cmp("lon", D("lon"), got.Lon);
        Cmp("alt_baro", D("alt_baro"), got.AltFt ?? 0, 0.5);
        Cmp("gs", D("gs"), got.SpeedKt ?? 0, 0.5);
        Cmp("track", D("track"), got.Heading ?? 0, 0.5);
    }

    public static string ReadMaybeGzip(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length > 2 && bytes[0] == 0x1F && bytes[1] == 0x8B)
        {
            using var ms = new MemoryStream(bytes);
            using var gz = new GZipStream(ms, CompressionMode.Decompress);
            using var outMs = new MemoryStream();
            gz.CopyTo(outMs);
            return System.Text.Encoding.UTF8.GetString(outMs.ToArray());
        }
        return System.Text.Encoding.UTF8.GetString(bytes);
    }
}
