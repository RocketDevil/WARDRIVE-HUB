using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Persistiert die importierten Tracks.
///
/// Pro Track werden vier Dateien abgelegt:
///   &lt;id&gt;.raw.gz        - die Original-CSV (byte-identisch, fuer "asis"-Uploads)
///   &lt;id&gt;.wigle16.gz   - die kanonische WiGLE-1.6-CSV (Basis fuer alle Konverter)
///   &lt;id&gt;.pts.bin       - die GPS-Punkte fuer die Karte
///   &lt;id&gt;.net.gz        - die Netz-Infos (MAC/SSID/RSSI) fuer die Popup-Anzeige
///
/// Dadurch koennen die Original-CSVs nach dem Import geloescht werden - die
/// Strecke bleibt auf der Karte und ist weiterhin uploadbar.
/// </summary>
public sealed class TrackStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = false };

    private readonly object _lock = new();
    private readonly SettingsStore _settings;
    private List<TrackInfo> _tracks = new();

    public TrackStore(SettingsStore settings)
    {
        _settings = settings;
        AppPaths.EnsureAll();
        LoadIndex();
        RepairIndex();
    }

    public IReadOnlyList<TrackInfo> All
    {
        get { lock (_lock) return _tracks.ToList(); }
    }

    public TrackInfo? Get(string id)
    {
        lock (_lock) return _tracks.FirstOrDefault(t => t.Id == id);
    }

    // ------------------------------------------------------------- Import

    public ImportResult ImportFolder(string folder, bool deleteAfter, List<string> notes)
    {
        var result = new ImportResult();
        if (!Directory.Exists(folder))
        {
            notes.Add($"Ordner nicht gefunden: {folder}");
            return result;
        }

        var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".wiglecsv", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var file in files)
        {
            try
            {
                var (track, isNew) = ImportFile(file);
                if (track is null) { result.Skipped++; continue; }
                result.Imported++;
                if (isNew) result.Notes.Add($"importiert: {Path.GetFileName(file)} ({track.PointCount} Punkte)");
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.Notes.Add($"Fehler bei {Path.GetFileName(file)}: {ex.Message}");
            }
        }

        if (deleteAfter)
        {
            foreach (var file in files)
            {
                try
                {
                    // Nur loeschen, wenn der Track wirklich gespeichert ist.
                    var id = ComputeId(file);
                    if (Get(id) is not null)
                    {
                        File.Delete(file);
                        result.Deleted++;
                    }
                }
                catch (Exception ex)
                {
                    result.Notes.Add($"Konnte {Path.GetFileName(file)} nicht loeschen: {ex.Message}");
                }
            }
        }

        RefreshSourceFlags();
        return result;
    }

    public ImportResult ImportFiles(IEnumerable<string> paths, bool deleteAfter)
    {
        var result = new ImportResult();
        foreach (var p in paths)
        {
            try
            {
                var (track, isNew) = ImportFile(p);
                if (track is null) { result.Skipped++; continue; }
                result.Imported++;
                result.Notes.Add($"importiert: {Path.GetFileName(p)} ({track.PointCount} Punkte)");
            }
            catch (Exception ex)
            {
                result.Failed++;
                result.Notes.Add($"Fehler bei {Path.GetFileName(p)}: {ex.Message}");
            }
        }
        RefreshSourceFlags();
        return result;
    }

    /// <summary>Importiert eine CSV-Datei. Gibt null zurueck, wenn nichts parsebar war.</summary>
    public (TrackInfo? Track, bool IsNew) ImportFile(string path)
    {
        var raw = File.ReadAllBytes(path);
        var id = ComputeId(path, raw);

        lock (_lock)
        {
            var existing = _tracks.FirstOrDefault(t => t.Id == id);
            if (existing is not null)
            {
                existing.SourcePath = path;
                existing.SourceFile = Path.GetFileName(path);
                existing.SourceBytes = raw.LongLength;
                existing.SourceStillExists = true;
                SaveIndex();
                return (existing, false);
            }
        }

        var text = DecodeText(raw);
        var parsed = CsvParser.Parse(text);
        if (parsed.Observations.Count == 0)
            return (null, false);

        var canonical = PayloadWriter.WriteWigle16(parsed.Observations);

        // Netze (MAC/SSID) deduplizieren, Punkte referenzieren den Index.
        var nets = new List<NetInfo>();
        var netIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var points = new List<(double lat, double lon, long ts, int net)>();
        var cellCount = 0;

        DateTimeOffset? first = null, last = null;
        double? minLat = null, minLon = null, maxLat = null, maxLon = null;

        for (var i = 0; i < parsed.Observations.Count; i++)
        {
            var o = parsed.Observations[i];
            if (o.IsCell) cellCount++;

            var key = o.Mac + "|" + o.Ssid;
            if (!netIndex.TryGetValue(key, out var ni))
            {
                ni = nets.Count;
                netIndex[key] = ni;
                nets.Add(new NetInfo { Mac = o.Mac, Ssid = o.Ssid, Rssi = o.Rssi, Type = o.Type });
            }

            if (!o.HasGps) continue;
            var ts = o.Time?.ToUnixTimeSeconds() ?? 0L;
            points.Add((o.Lat!.Value, o.Lon!.Value, ts, ni));

            if (o.Time.HasValue)
            {
                if (first is null || o.Time < first) first = o.Time;
                if (last is null || o.Time > last) last = o.Time;
            }
            minLat = minLat is null ? o.Lat : Math.Min(minLat.Value, o.Lat.Value);
            maxLat = maxLat is null ? o.Lat : Math.Max(maxLat.Value, o.Lat.Value);
            minLon = minLon is null ? o.Lon : Math.Min(minLon.Value, o.Lon.Value);
            maxLon = maxLon is null ? o.Lon : Math.Max(maxLon.Value, o.Lon.Value);
        }

        var info = new TrackInfo
        {
            Id = id,
            Name = Path.GetFileNameWithoutExtension(path),
            SourcePath = path,
            SourceFile = Path.GetFileName(path),
            SourceBytes = raw.LongLength,
            ImportedAt = DateTimeOffset.Now,
            FirstSeen = first,
            LastSeen = last,
            PointCount = points.Count,
            RowCount = parsed.Observations.Count,
            CellCount = cellCount,
            Format = parsed.Format.ToString().ToLowerInvariant(),
            MinLat = minLat, MinLon = minLon, MaxLat = maxLat, MaxLon = maxLon,
            SourceStillExists = true,
            RawFile = id + ".raw.gz",
            CanonicalFile = id + ".wigle16.gz",
            PointsFile = id + ".pts.bin",
            NetFile = id + ".net.gz"
        };

        WriteGz(Path.Combine(AppPaths.TracksDir, info.RawFile), raw);
        WriteGz(Path.Combine(AppPaths.TracksDir, info.CanonicalFile), Encoding.UTF8.GetBytes(canonical));
        WriteGz(Path.Combine(AppPaths.TracksDir, info.NetFile),
            JsonSerializer.SerializeToUtf8Bytes(nets, JsonOpts));
        WritePoints(Path.Combine(AppPaths.TracksDir, info.PointsFile), points);

        lock (_lock)
        {
            _tracks.Add(info);
            SaveIndex();
        }
        return (info, true);
    }

    /// <summary>
    /// Fuehrt mehrere Tracks zu einem neuen zusammen (Idee: Ringmast4r/csv-merger).
    /// Arbeitet auf dem kanonischen Wigle-1.6-Stand - geht also auch, wenn die
    /// Original-CSVs schon geloescht wurden. Duplikate koennen entfernt werden.
    /// </summary>
    public TrackInfo? MergeTracks(IEnumerable<string> ids, bool removeDuplicates, string name = "merged")
    {
        var wanted = ids.ToHashSet();
        var sources = _tracks.Where(t => wanted.Contains(t.Id)).ToList();
        if (sources.Count == 0) return null;

        var rows = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var dupes = 0;

        foreach (var src in sources)
        {
            var text = GetCanonicalText(src);
            if (text.Length == 0) continue;

            var lines = text.Split('\n');
            var start = lines.Length > 2 ? 2 : lines.Length;   // Pre-Header + Header ueberspringen
            for (var i = start; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd('\r');
                if (line.Trim().Length == 0) continue;
                if (removeDuplicates && !seen.Add(line)) { dupes++; continue; }
                rows.Add(line);
            }
        }

        if (rows.Count == 0) return null;

        var sb = new System.Text.StringBuilder();
        sb.Append(PayloadWriter.Wigle16Preamble("wardrive-hub", "PURE-MERGED")).Append('\n');
        sb.Append(PayloadWriter.Wigle16Header).Append('\n');
        foreach (var r in rows) sb.Append(r).Append('\n');
        var merged = sb.ToString();

        var id = ComputeId(name + ".csv", System.Text.Encoding.UTF8.GetBytes(merged));

        // Punkte und Netze neu berechnen
        var parsed = CsvParser.Parse(merged);
        var nets = new List<NetInfo>();
        var netIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var points = new List<(double lat, double lon, long ts, int net)>();
        double? minLat = null, minLon = null, maxLat = null, maxLon = null;
        DateTimeOffset? first = null, last = null;

        foreach (var o in parsed.Observations)
        {
            var key = o.Mac + "|" + o.Ssid;
            if (!netIndex.TryGetValue(key, out var ni))
            {
                ni = nets.Count;
                netIndex[key] = ni;
                nets.Add(new NetInfo { Mac = o.Mac, Ssid = o.Ssid, Rssi = o.Rssi, Type = o.Type });
            }
            if (!o.HasGps) continue;
            points.Add((o.Lat!.Value, o.Lon!.Value, o.Time?.ToUnixTimeSeconds() ?? 0L, ni));
            if (o.Time.HasValue)
            {
                if (first is null || o.Time < first) first = o.Time;
                if (last is null || o.Time > last) last = o.Time;
            }
            minLat = minLat is null ? o.Lat : Math.Min(minLat.Value, o.Lat.Value);
            maxLat = maxLat is null ? o.Lat : Math.Max(maxLat.Value, o.Lat.Value);
            minLon = minLon is null ? o.Lon : Math.Min(minLon.Value, o.Lon.Value);
            maxLon = maxLon is null ? o.Lon : Math.Max(maxLon.Value, o.Lon.Value);
        }

        var info = new TrackInfo
        {
            Id = id,
            Name = $"{name} ({sources.Count} Quellen)",
            SourcePath = "",
            SourceFile = name + ".csv",
            SourceBytes = merged.Length,
            ImportedAt = DateTimeOffset.Now,
            FirstSeen = first,
            LastSeen = last,
            PointCount = points.Count,
            RowCount = parsed.Observations.Count,
            CellCount = parsed.Observations.Count(o => o.IsCell),
            Format = "wigle16",
            MinLat = minLat, MinLon = minLon, MaxLat = maxLat, MaxLon = maxLon,
            SourceStillExists = false,
            RawFile = id + ".raw.gz",
            CanonicalFile = id + ".wigle16.gz",
            PointsFile = id + ".pts.bin",
            NetFile = id + ".net.gz"
        };

        WriteGz(Path.Combine(AppPaths.TracksDir, info.RawFile), System.Text.Encoding.UTF8.GetBytes(merged));
        WriteGz(Path.Combine(AppPaths.TracksDir, info.CanonicalFile), System.Text.Encoding.UTF8.GetBytes(merged));
        WriteGz(Path.Combine(AppPaths.TracksDir, info.NetFile), JsonSerializer.SerializeToUtf8Bytes(nets, JsonOpts));
        WritePoints(Path.Combine(AppPaths.TracksDir, info.PointsFile), points);

        lock (_lock)
        {
            _tracks.RemoveAll(t => t.Id == id);
            _tracks.Add(info);
            SaveIndex();
        }

        Console.WriteLine($"merge: {sources.Count} Tracks -> {rows.Count} Zeilen ({dupes} Duplikate entfernt)");
        return info;
    }

    public bool Delete(string id, bool deleteSource)
    {
        TrackInfo? info;
        lock (_lock)
        {
            info = _tracks.FirstOrDefault(t => t.Id == id);
            if (info is null) return false;
            _tracks.Remove(info);
            SaveIndex();
        }

        foreach (var f in new[] { info.RawFile, info.CanonicalFile, info.PointsFile, info.NetFile })
        {
            if (string.IsNullOrEmpty(f)) continue;
            try { File.Delete(Path.Combine(AppPaths.TracksDir, f)); } catch { }
        }

        if (deleteSource && !string.IsNullOrEmpty(info.SourcePath) && File.Exists(info.SourcePath))
        {
            try { File.Delete(info.SourcePath); } catch { }
        }
        return true;
    }

    // ------------------------------------------------------------- Zugriff

    public byte[] GetRawBytes(TrackInfo track)
    {
        var p = Path.Combine(AppPaths.TracksDir, track.RawFile);
        if (!File.Exists(p)) return Array.Empty<byte>();
        return ReadGz(p);
    }

    /// <summary>Die kanonische WiGLE-1.6-CSV (dekomprimiert).</summary>
    public string GetCanonicalText(TrackInfo track)
    {
        var p = Path.Combine(AppPaths.TracksDir, track.CanonicalFile);
        if (!File.Exists(p)) return "";
        return Encoding.UTF8.GetString(ReadGz(p));
    }

    public List<Observation> GetObservations(TrackInfo track)
    {
        var text = GetCanonicalText(track);
        if (text.Length == 0) return new List<Observation>();
        return CsvParser.Parse(text).Observations;
    }

    public List<NetInfo> GetNets(TrackInfo track)
    {
        var p = Path.Combine(AppPaths.TracksDir, track.NetFile);
        if (!File.Exists(p)) return new List<NetInfo>();
        return JsonSerializer.Deserialize<List<NetInfo>>(ReadGz(p), JsonOpts) ?? new List<NetInfo>();
    }

    public (double lat, double lon, long ts, int net)[] GetPoints(TrackInfo track)
    {
        var p = Path.Combine(AppPaths.TracksDir, track.PointsFile);
        if (!File.Exists(p)) return Array.Empty<(double, double, long, int)>();
        return ReadPoints(p);
    }

    public void RefreshSourceFlags()
    {
        lock (_lock)
        {
            var changed = false;
            foreach (var t in _tracks)
            {
                var exists = !string.IsNullOrEmpty(t.SourcePath) && File.Exists(t.SourcePath);
                if (t.SourceStillExists != exists) { t.SourceStillExists = exists; changed = true; }
            }
            if (changed) SaveIndex();
        }
    }

    // ------------------------------------------------------------- Dateien

    private static void WriteGz(string path, byte[] data)
    {
        using var fs = File.Create(path);
        using var gz = new GZipStream(fs, CompressionLevel.Optimal);
        gz.Write(data, 0, data.Length);
    }

    private static byte[] ReadGz(string path)
    {
        using var fs = File.OpenRead(path);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var ms = new MemoryStream();
        gz.CopyTo(ms);
        return ms.ToArray();
    }

    private static void WritePoints(string path, List<(double lat, double lon, long ts, int net)> points)
    {
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);
        bw.Write(new byte[] { (byte)'W', (byte)'D', (byte)'H', (byte)'U', (byte)'B', (byte)'P', (byte)'T', (byte)'1' });
        bw.Write(1);
        bw.Write(points.Count);
        foreach (var p in points)
        {
            bw.Write((float)p.lat);
            bw.Write((float)p.lon);
            bw.Write(p.ts);
            bw.Write(p.net);
        }
    }

    private static (double lat, double lon, long ts, int net)[] ReadPoints(string path)
    {
        using var fs = File.OpenRead(path);
        using var br = new BinaryReader(fs);
        var magic = br.ReadBytes(8);
        if (magic.Length < 8) return Array.Empty<(double, double, long, int)>();
        br.ReadInt32();
        var count = br.ReadInt32();
        if (count < 0) return Array.Empty<(double, double, long, int)>();

        var arr = new (double lat, double lon, long ts, int net)[count];
        try
        {
            for (var i = 0; i < count; i++)
            {
                arr[i] = (br.ReadSingle(), br.ReadSingle(), br.ReadInt64(), br.ReadInt32());
            }
        }
        catch (EndOfStreamException)
        {
            // Aeltere Punkt-Dateien hatten 16 Byte je Punkt (int-Zeitstempel).
            // Dann lieber die vorhandenen Punkte lesen als gar keine.
            var legacy = ReadPointsLegacy(path);
            return legacy;
        }
        return arr;
    }

    /// <summary>Leser fuer das alte 16-Byte-Punktfomat (float,float,int,int).</summary>
    private static (double lat, double lon, long ts, int net)[] ReadPointsLegacy(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            using var br = new BinaryReader(fs);
            br.ReadBytes(8);
            br.ReadInt32();
            var count = br.ReadInt32();
            var arr = new (double lat, double lon, long ts, int net)[count];
            for (var i = 0; i < count; i++)
            {
                arr[i] = (br.ReadSingle(), br.ReadSingle(), br.ReadInt32(), br.ReadInt32());
            }
            return arr;
        }
        catch (Exception)
        {
            return Array.Empty<(double, double, long, int)>();
        }
    }

    private static string DecodeText(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        // UTF-8 mit Fallback auf Latin1, falls die Dekodierung scheitert.
        try
        {
            var strict = new UTF8Encoding(false, true);
            return strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    public static string ComputeId(string path, byte[]? raw = null)
    {
        raw ??= File.Exists(path) ? File.ReadAllBytes(path) : Array.Empty<byte>();
        var hash = SHA1.HashData(raw);
        var slug = new string(Path.GetFileNameWithoutExtension(path)
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray());
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        slug = slug.Trim('-').ToLowerInvariant();
        if (slug.Length == 0) slug = "track";
        if (slug.Length > 48) slug = slug[..48];
        return $"{slug}-{Convert.ToHexString(hash)[..8].ToLowerInvariant()}";
    }

    // ------------------------------------------------------------- Index

    private string IndexFile => Path.Combine(AppPaths.TracksDir, "index.json");

    private void LoadIndex()
    {
        try
        {
            if (File.Exists(IndexFile))
            {
                var json = File.ReadAllText(IndexFile);
                _tracks = JsonSerializer.Deserialize<List<TrackInfo>>(json, JsonOpts) ?? new List<TrackInfo>();
            }
        }
        catch { _tracks = new List<TrackInfo>(); }
    }

    private void SaveIndex()
    {
        try
        {
            var tmp = IndexFile + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_tracks, JsonOpts));
            File.Move(tmp, IndexFile, overwrite: true);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("track index write failed: " + ex.Message);
        }
    }

    // ------------------------------------------------------------- Reparatur

    /// <summary>
    /// Baut den Index aus vorhandenen Archiven neu auf, falls Eintraege fehlen.
    ///
    /// Das passiert, wenn der Index verloren geht (z.B. beim Umzug der Daten
    /// nach %APPDATA%) oder wenn Archive aus einer aelteren Version stammen,
    /// deren Dateinamen kein Hash-Suffix hatten. Ohne diesen Schritt waeren
    /// die importierten Strecken unsichtbar, obwohl die Dateien da sind.
    /// </summary>
    private void RepairIndex()
    {
        try
        {
            if (!Directory.Exists(AppPaths.TracksDir)) return;

            var rawFiles = Directory.EnumerateFiles(AppPaths.TracksDir, "*.raw.gz").ToList();
            if (rawFiles.Count == 0) return;

            var repaired = 0;
            foreach (var rawFile in rawFiles)
            {
                var id = Path.GetFileName(rawFile);
                id = id[..id.LastIndexOf(".raw.gz", StringComparison.OrdinalIgnoreCase)];

                lock (_lock) { if (_tracks.Any(t => t.Id == id)) continue; }

                // Nur vollstaendige Archive benutzen (roh + kanonisch + Punkte)
                var canonical = Path.Combine(AppPaths.TracksDir, id + ".wigle16.gz");
                var points = Path.Combine(AppPaths.TracksDir, id + ".pts.bin");
                if (!File.Exists(canonical) || !File.Exists(points)) continue;

                var info = RebuildFromArchive(id, rawFile, canonical, points);
                if (info is null) continue;

                lock (_lock) { _tracks.Add(info); }
                repaired++;
            }

            if (repaired > 0)
            {
                SaveIndex();
                Console.WriteLine($"track index repaired: {repaired} archive(s) recovered");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("track index repair failed: " + ex.Message);
        }
    }

    private TrackInfo? RebuildFromArchive(string id, string rawFile, string canonical, string pointsFile)
    {
        try
        {
            var raw = ReadGz(rawFile);
            var text = DecodeText(raw);
            var parsed = CsvParser.Parse(text);
            if (parsed.Observations.Count == 0) return null;

            var nets = new List<NetInfo>();
            var netIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var pts = new List<(double lat, double lon, long ts, int net)>();
            var cellCount = 0;
            DateTimeOffset? first = null, last = null;
            double? minLat = null, minLon = null, maxLat = null, maxLon = null;

            for (var i = 0; i < parsed.Observations.Count; i++)
            {
                var o = parsed.Observations[i];
                if (o.IsCell) cellCount++;

                var key = o.Mac + "|" + o.Ssid;
                if (!netIndex.TryGetValue(key, out var ni))
                {
                    ni = nets.Count;
                    netIndex[key] = ni;
                    nets.Add(new NetInfo { Mac = o.Mac, Ssid = o.Ssid, Rssi = o.Rssi, Type = o.Type });
                }

                if (!o.HasGps) continue;
                var ts = o.Time?.ToUnixTimeSeconds() ?? 0L;
                pts.Add((o.Lat!.Value, o.Lon!.Value, ts, ni));
                if (o.Time.HasValue)
                {
                    if (first is null || o.Time < first) first = o.Time;
                    if (last is null || o.Time > last) last = o.Time;
                }
                minLat = minLat is null ? o.Lat : Math.Min(minLat.Value, o.Lat.Value);
                maxLat = maxLat is null ? o.Lat : Math.Max(maxLat.Value, o.Lat.Value);
                minLon = minLon is null ? o.Lon : Math.Min(minLon.Value, o.Lon.Value);
                maxLon = maxLon is null ? o.Lon : Math.Max(maxLon.Value, o.Lon.Value);
            }

            var netFile = Path.Combine(AppPaths.TracksDir, id + ".net.gz");
            WriteGz(netFile, JsonSerializer.SerializeToUtf8Bytes(nets, JsonOpts));

            // Punkt- und kanonische Datei neu schreiben: Archive aus aelteren
            // Versionen hatten ein anderes Format und waeren sonst unlesbar.
            WritePoints(pointsFile, pts);
            WriteGz(canonical, Encoding.UTF8.GetBytes(PayloadWriter.WriteWigle16(parsed.Observations)));

            return new TrackInfo
            {
                Id = id,
                Name = id,
                SourcePath = "",
                SourceFile = "",
                SourceBytes = raw.LongLength,
                ImportedAt = File.GetLastWriteTimeUtc(rawFile),
                FirstSeen = first,
                LastSeen = last,
                PointCount = pts.Count,
                RowCount = parsed.Observations.Count,
                CellCount = cellCount,
                Format = parsed.Format.ToString().ToLowerInvariant(),
                MinLat = minLat, MinLon = minLon, MaxLat = maxLat, MaxLon = maxLon,
                SourceStillExists = false,
                RawFile = id + ".raw.gz",
                CanonicalFile = id + ".wigle16.gz",
                PointsFile = id + ".pts.bin",
                NetFile = id + ".net.gz"
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("archive rebuild failed (" + id + "): " + ex.Message);
            return null;
        }
    }
}
