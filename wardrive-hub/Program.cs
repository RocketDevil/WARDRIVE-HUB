using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Json;
using WardriveHub.Models;
using WardriveHub.Services;

var builder = WebApplication.CreateBuilder(args);

// always find wwwroot and data next to the project.
var contentRoot = Directory.Exists(Path.Combine(AppPaths.Root, "wwwroot"))
    ? AppPaths.Root
    : AppContext.BaseDirectory;
builder.WebHost.UseContentRoot(contentRoot);
builder.WebHost.UseStaticWebAssets();

if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]))
{
    var port = Environment.GetEnvironmentVariable("WARDROVE_HUB_PORT") ?? "8787";
    builder.WebHost.ConfigureKestrel(k => k.ListenLocalhost(int.Parse(port)));
}

builder.Services.Configure<JsonOptions>(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});

builder.Services.AddSingleton<SettingsStore>();
builder.Services.AddSingleton<TrackStore>();
builder.Services.AddSingleton<LiveState>();
builder.Services.AddSingleton<BudgetTracker>();
builder.Services.AddSingleton<SentRegistry>();
builder.Services.AddSingleton<T0stBrotService>();
builder.Services.AddSingleton<UpdateChecker>();
builder.Services.AddSingleton<ParityTest>();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<TargetUploader>();
builder.Services.AddSingleton<UploadQueue>();

var app = builder.Build();

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "no-store, must-revalidate";
    }
});

// ----------------------------------------------------------------- Targets

app.MapGet("/api/live/adsb/export", (LiveState live) =>
{
    // dump1090-style JSON - the way Muninn outputs it: the format that the
    // WDGWars web form accepts via drag & drop.
    var (list, _) = live.GetAircraft();
    var json = PayloadWriter.WriteDump1090Fa(list);
    var bytes = Encoding.UTF8.GetBytes(json);
    return Results.File(bytes, "application/json", "aircraft.json");
});

app.MapGet("/api/selftest/adsb", (ParityTest parity) =>
{
    var results = parity.Run();
    return Results.Ok(new
    {
        Total = results.Count,
        Passed = results.Count(r => r.Ok),
        Failed = results.Count(r => !r.Ok),
        Results = results
    });
});

app.MapGet("/api/sent", (SentRegistry sent) => Results.Ok(new
{
    day = SentRegistry.Day(),
    counts = sent.Counts()
}));

app.MapGet("/api/cells/from-tracks", (TrackStore tracks) =>
{
    // Collect all cell observations from the imported tracks.
    var cells = new Dictionary<string, object>();
    var byPlmn = new Dictionary<string, List<string>>();

    foreach (var t in tracks.All)
    {
        List<Observation> obs;
        try { obs = tracks.GetObservations(t); }
        catch { continue; }

        foreach (var o in obs)
        {
            if (!o.IsCell || !o.HasGps) continue;
            var key = T0stBrotService.ParseCellKey(o.Mac);
            if (key is null) continue;

            var plmn = $"{key.Value.Mcc},{key.Value.Mnc}";
            if (!byPlmn.TryGetValue(plmn, out var ids))
            {
                ids = new List<string>();
                byPlmn[plmn] = ids;
            }
            if (!ids.Contains(o.Mac)) ids.Add(o.Mac);

            var id = $"{o.Mac}|{o.Lat:F5}|{o.Lon:F5}";
            if (cells.ContainsKey(id)) continue;

            cells[id] = new
            {
                mac = o.Mac,
                mcc = key.Value.Mcc,
                mnc = key.Value.Mnc,
                cid = key.Value.Cid,
                lac = T0stBrotService.LacFrom(o.Mac),
                standard = o.Type switch
                {
                    "GSM" => 1,
                    "WCDMA" => 7,
                    "LTE" => 8,
                    "NR" => 15,
                    _ => 8
                },
                type = o.Type,
                lat = o.Lat,
                lon = o.Lon,
                ssi = o.Rssi,
                track = t.Name
            };
        }
    }

    return Results.Ok(new
    {
        count = cells.Count,
        items = cells.Values,
        plmns = byPlmn.ToDictionary(k => k.Key, v => v.Value)
    });
});

app.MapPost("/api/cells/check", async (CheckCellsRequest? req, T0stBrotService cells, CancellationToken ct) =>
{
    var wanted = (req?.Cells ?? new List<int[]>())
        .Where(c => c.Length >= 3)
        .Select(c => (c[0], c[1], (long)c[2]))
        .ToList();
    var res = await cells.CheckCellsAsync(wanted, ct);
    return Results.Ok(res);
});

app.MapGet("/api/cells/measurements", async (int? mcc, int? mnc, int? limit, T0stBrotService cells, CancellationToken ct) =>
{
    var list = await cells.GetMeasurementsAsync(mcc, mnc, Math.Clamp(limit ?? 20000, 100, 200_000), ct);
    return Results.Ok(new
    {
        count = list.Count,
        source = T0stBrotService.Base,
        docs = T0stBrotService.Docs,
        items = list
    });
});

app.MapGet("/api/cells/info", async (int mcc, int mnc, long cid, T0stBrotService cells, CancellationToken ct) =>
{
    var info = await cells.GetCellInfoAsync(mcc, mnc, cid, ct);
    if (info is null) return Results.NotFound(new { error = "keine Info zu dieser Zelle" });
    return Results.Ok(new { cell = info, source = T0stBrotService.Base });
});

app.MapGet("/api/version", (SettingsStore store) => Results.Ok(new
{
    current = AppPaths.Version,
    dataPath = AppPaths.Data,
    portable = AppPaths.Portable,
    programPath = AppPaths.Root,
    updateUrl = store.Get().UpdateUrl
}));

app.MapGet("/api/update/check", async (UpdateChecker upd, bool? force, CancellationToken ct) =>
    Results.Ok(await upd.CheckAsync(force ?? false, ct)));

app.MapPost("/api/update/apply", async (UpdateChecker upd, IHostApplicationLifetime life, CancellationToken ct) =>
{
    var info = await upd.CheckAsync(true, ct);
    if (!info.Available)
        return Results.BadRequest(new { error = "kein Update verfuegbar" });

    string? cmd;
    try { cmd = await upd.StageAsync(info, ct); }
    catch (Exception ex) { return Results.BadRequest(new { error = ex.Message }); }

    if (cmd is null) return Results.BadRequest(new { error = "keine Download-URL hinterlegt" });

    // The script waits for the end of this process, replaces the files
    // and starts the hub again.
    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c \"{cmd}\"")
    {
        UseShellExecute = false,
        CreateNoWindow = true
    });

    _ = Task.Delay(2000).ContinueWith(_ => life.StopApplication());
    return Results.Ok(new { ok = true, restarting = true, version = info.Latest });
});

app.MapGet("/api/budget", (BudgetTracker budget, UploadQueue queue) =>
{
    var today = budget.TodayScopes();
    return Results.Ok(new
    {
        Day = DateTime.UtcNow.ToString("yyyy-MM-dd"),
        Scopes = today.Select(kv => new
        {
            Scope = kv.Key,
            UsedBytes = kv.Value,
            UsedMb = Math.Round(kv.Value / 1024.0 / 1024.0, 1)
        }).ToList()
    });
});

app.MapPost("/api/budget/reset", (BudgetTracker budget, ResetBudgetRequest? req) =>
{
    budget.Reset(req?.Scope);
    return Results.Ok(new { ok = true });
});

// Firmware downloads run through our server: the browser may not fetch
// foreign URLs (GitHub releases) directly because of CORS.
var firmwareHosts = new[]
{
    "github.com", "raw.githubusercontent.com", "objects.githubusercontent.com",
    "release.meshtastic.org", "nightly.meshtastic.org", "flasher.meshcore.io"
};

app.MapGet("/api/firmware/file", async (string url, HttpClient http) =>
{
    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        return Results.BadRequest(new { error = "ungueltige URL" });
    if (!firmwareHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
        return Results.BadRequest(new { error = "Host nicht erlaubt: " + uri.Host });

    try
    {
        using var resp = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
        if (!resp.IsSuccessStatusCode)
            return Results.BadRequest(new { error = $"HTTP {(int)resp.StatusCode} beim Download" });

        // Read fully: the response must not be disposed before
        // the stream is delivered.
        var bytes = await resp.Content.ReadAsByteArrayAsync();
        var type = resp.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
        return Results.File(bytes, type, Path.GetFileName(uri.LocalPath));
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

// Manifest for esp-web-tools: tells the element firmware and offset.
app.MapGet("/api/firmware/manifest", (string name, string version, string url, int offset, string chip) =>
{
    var chipFamily = string.IsNullOrWhiteSpace(chip) ? "ESP32" : chip;
    // Use local paths directly, foreign URLs via the proxy (CORS).
    var proxied = url.StartsWith("/")
        ? url
        : "/api/firmware/file?url=" + Uri.EscapeDataString(url);
    var manifest = new
    {
        name = string.IsNullOrWhiteSpace(name) ? "Firmware" : name,
        version = string.IsNullOrWhiteSpace(version) ? "1.0" : version,
        new_install_prompt_erase = true,
        builds = new[]
        {
            new
            {
                chipFamily,
                parts = new[] { new { path = proxied, offset } }
            }
        }
    };
    return Results.Json(manifest);
});

// Cache local firmware so that esp-web-tools can reload it by URL
// (the manifest format cannot handle blob URLs).
app.MapPost("/api/firmware/local", async (HttpRequest request) =>
{
    if (!request.HasFormContentType) return Results.BadRequest(new { error = "kein multipart-Formular" });
    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file is null) return Results.BadRequest(new { error = "keine Datei" });

    var dir = Path.Combine(AppPaths.Data, "firmware");
    Directory.CreateDirectory(dir);
    var id = Guid.NewGuid().ToString("N")[..12];
    var ext = Path.GetExtension(file.FileName);
    var path = Path.Combine(dir, id + ext);
    using (var fs = File.Create(path))
        await file.CopyToAsync(fs);

    return Results.Ok(new
    {
        id,
        name = file.FileName,
        url = $"/api/firmware/local/{id}{ext}",
        bytes = new FileInfo(path).Length
    });
});

app.MapGet("/api/firmware/local/{id}", (string id) =>
{
    var dir = Path.Combine(AppPaths.Data, "firmware");
    if (!Directory.Exists(dir)) return Results.NotFound();
    var file = Directory.GetFiles(dir, id + "*").FirstOrDefault();
    if (file is null) return Results.NotFound();
    return Results.File(file, "application/octet-stream", Path.GetFileName(file));
});

app.MapGet("/api/targets", (SettingsStore store) => Results.Ok(
    TargetRegistry.All().Select(t => new
    {
        t.Id,
        t.Name,
        t.Description,
        t.Homepage,
        t.DocsUrl,
        t.Tag,
        t.Unavailable,
        t.UnavailableNote,
        t.NoAuth,
        t.CellOnly,
        t.CredentialScope,
        Scope = t.Scope,
        Kinds = t.Kinds.Select(k => k.Label()).ToList(),
        Format = t.Format.ToString(),
        AcceptsWigle16 = t.AcceptsWigle16,
        Enabled = store.IsEnabled(t.Id),
        Options = t.Options.Select(o => new
        {
            Key = o,
            Value = store.GetOption(t.Scope, o, "")
        }).ToList(),
        Credentials = t.Credentials.Select(c => new
        {
            c.Key,
            c.Label,
            c.Placeholder,
            c.Secret,
            c.Help,
            c.Link,
            c.LinkLabel,
            HasValue = !string.IsNullOrWhiteSpace(store.GetSecret(t.Scope, c.Key))
        }).ToList()
    })));

// ------------------------------------------------------------------- Ports

app.MapGet("/api/ports", () =>
{
    var ports = PortScanner.Scan();
    return Results.Ok(new
    {
        Count = ports.Count,
        Ports = ports,
        Simple = PortScanner.SimplePorts()
    });
});

// ------------------------------------------------------------------ Scans

app.MapPost("/api/scan/adsb", (LiveState live) => Results.Ok(live.ScanAdsb()));

app.MapPost("/api/scan/mesh", (LiveState live) => Results.Ok(live.ScanMesh()));

app.MapGet("/api/live/adsb", (LiveState live) =>
{
    var (list, at) = live.GetAircraft();
    return Results.Ok(new { Count = list.Count, At = at, Aircraft = list });
});

app.MapGet("/api/live/mesh", (LiveState live) =>
{
    var (list, at) = live.GetNodes();
    return Results.Ok(new { Count = list.Count, At = at, Nodes = list });
});

// ------------------------------------------------------------- Settings

app.MapGet("/api/settings", (SettingsStore store) =>
{
    var s = store.Get();
    var targets = new Dictionary<string, object>();
    foreach (var (id, t) in s.Targets)
    {
        targets[id] = new
        {
            t.Enabled,
            Options = t.Options,
            Values = t.Values.Keys.ToDictionary(k => k, k => "")
        };
    }
    return Results.Ok(new
    {
        s.CsvFolders,
        s.DeleteCsvAfterImport,
        s.AutoImportOnStart,
        s.DeleteCsvAfterUpload,
        s.ConvertInBackground,
        s.Map,
        s.Adsb,
        s.Mesh,
        s.Favorites,
        s.UpdateUrl,
        Targets = targets
    });
});

app.MapPut("/api/settings", async (HttpRequest request, SettingsStore store) =>
{
    using var reader = new StreamReader(request.Body, Encoding.UTF8);
    var raw = await reader.ReadToEndAsync();
    if (string.IsNullOrWhiteSpace(raw)) return Results.BadRequest(new { error = "leerer Body" });

    var body = JsonSerializer.Deserialize<SettingsPayload>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    if (body is null) return Results.BadRequest(new { error = "ungueltiges JSON" });

    var incoming = new AppSettings
    {
        // Only overwrite what was actually sent.
        CsvFolders = body.CsvFolders ?? store.Get().CsvFolders,
        DeleteCsvAfterImport = body.DeleteCsvAfterImport,
        AutoImportOnStart = body.AutoImportOnStart,
        DeleteCsvAfterUpload = body.DeleteCsvAfterUpload,
        ConvertInBackground = body.ConvertInBackground,
        Map = body.Map ?? store.Get().Map,
        Adsb = body.Adsb ?? store.Get().Adsb,
        Mesh = body.Mesh ?? store.Get().Mesh,
        Favorites = body.Favorites ?? store.Get().Favorites,
        UpdateUrl = body.UpdateUrl ?? store.Get().UpdateUrl
    };

    var newSecrets = new Dictionary<string, Dictionary<string, string>>();
    foreach (var (id, t) in body.Targets ?? new Dictionary<string, TargetPayload>())
    {
        incoming.Targets[id] = new TargetSettings
        {
            Enabled = t.Enabled,
            Options = t.Options ?? new Dictionary<string, string>()
        };

        var secrets = new Dictionary<string, string>();
        foreach (var (k, v) in t.Values ?? new Dictionary<string, string>())
        {
            if (!string.IsNullOrEmpty(v)) secrets[k] = v;
        }
        if (secrets.Count > 0) newSecrets[id] = secrets;
    }

    var saved = store.Save(incoming, newSecrets, body.Clear?.ToHashSet());
    return Results.Ok(new { ok = true, saved.CsvFolders });
});

app.MapPost("/api/settings/test", async (TestRequest req, TargetUploader uploader) =>
{
    var spec = TargetRegistry.Get(req.TargetId);
    if (spec is null) return Results.NotFound(new { error = "unbekanntes Ziel" });
    var res = await uploader.TestAsync(spec);
    return Results.Ok(res);
});

// ----------------------------------------------------------------- Tracks

app.MapGet("/api/tracks", (TrackStore tracks) =>
{
    tracks.RefreshSourceFlags();
    return Results.Ok(tracks.All);
});

app.MapPost("/api/tracks/import", (ImportRequest req, TrackStore tracks, SettingsStore store) =>
{
    var folders = req.Folders is { Length: > 0 }
        ? req.Folders
        : store.Get().CsvFolders;

    var result = new ImportResult();
    foreach (var folder in folders)
    {
        var r = tracks.ImportFolder(folder, req.DeleteAfter, result.Notes);
        result.Imported += r.Imported;
        result.Skipped += r.Skipped;
        result.Failed += r.Failed;
        result.Deleted += r.Deleted;
        result.Notes.AddRange(r.Notes);
    }
    return Results.Ok(result);
});

app.MapPost("/api/tracks/import-files", async (HttpRequest request, TrackStore tracks, LiveState live) =>
{
    if (!request.HasFormContentType) return Results.BadRequest(new { error = "kein multipart-Formular" });

    var form = await request.ReadFormAsync();
    var kind = form["kind"].ToString();
    if (!DataKinds.TryParse(kind, out var dataKind)) dataKind = DataKind.Wardrive;

    // Several files at once: for ADS-B/Mesh they are merged into one source,
    // for Wardrive they are imported as separate tracks.
    if (dataKind != DataKind.Wardrive)
    {
        var texts = new List<(string, string)>();
        foreach (var file in form.Files)
        {
            using var sr = new StreamReader(file.OpenReadStream());
            texts.Add((file.FileName, await sr.ReadToEndAsync()));
        }
        var res = live.LoadFiles(dataKind, texts);
        return Results.Ok(res);
    }

    var deleteAfter = form["delete"].ToString() == "true";
    var result = new ImportResult();
    var newIds = new List<string>();

    var tmpDir = Path.Combine(AppPaths.Data, "tmp");
    Directory.CreateDirectory(tmpDir);

    foreach (var file in form.Files)
    {
        var safe = Path.GetFileName(file.FileName);
        var tmp = Path.Combine(tmpDir, Guid.NewGuid().ToString("N")[..8] + "_" + safe);
        using (var fs = File.Create(tmp))
            await file.CopyToAsync(fs);

        try
        {
            var (track, _) = tracks.ImportFile(tmp);
            if (track is null) { result.Skipped++; result.Notes.Add($"nicht parsebar: {safe}"); continue; }
            result.Imported++;
            newIds.Add(track.Id);
            result.Notes.Add($"importiert: {safe} ({track.PointCount} Punkte)");
        }
        catch (Exception ex)
        {
            result.Failed++;
            result.Notes.Add($"Fehler bei {safe}: {ex.Message}");
        }
        finally
        {
            try { File.Delete(tmp); } catch { }
        }
    }

    return Results.Ok(new
    {
        result.Imported,
        result.Skipped,
        result.Failed,
        result.Deleted,
        result.Notes,
        TrackIds = newIds
    });
});

app.MapPost("/api/tracks/merge", (MergeRequest? req, TrackStore tracks) =>
{
    if (req?.TrackIds is null || req.TrackIds.Length == 0)
        return Results.BadRequest(new { error = "keine Tracks gewaehlt" });
    var track = tracks.MergeTracks(req.TrackIds, req.RemoveDuplicates, string.IsNullOrWhiteSpace(req.Name) ? "merged" : req.Name);
    if (track is null) return Results.BadRequest(new { error = "nichts zusammenfuehrbar" });
    return Results.Ok(track);
});

app.MapDelete("/api/tracks/{id}", (string id, bool? deleteSource, TrackStore tracks) =>
{
    var ok = tracks.Delete(id, deleteSource ?? false);
    return ok ? Results.Ok(new { ok = true }) : Results.NotFound(new { error = "Track nicht gefunden" });
});

// ------------------------------------------------------------------- Map

// Points as binary buffer: "PTS1" | int32 count | count * (float lat, float lon, int32 ts, int32 net)
app.MapGet("/api/tracks/{id}/points", (string id, TrackStore tracks) =>
{
    var track = tracks.Get(id);
    if (track is null) return Results.NotFound();

    var pts = tracks.GetPoints(track);
    var buf = new byte[8 + pts.Length * 16];
    "PTS1"u8.CopyTo(buf);
    BitConverter.TryWriteBytes(buf.AsSpan(4), pts.Length);
    var off = 8;
    foreach (var p in pts)
    {
        BitConverter.TryWriteBytes(buf.AsSpan(off), (float)p.lat); off += 4;
        BitConverter.TryWriteBytes(buf.AsSpan(off), (float)p.lon); off += 4;
        BitConverter.TryWriteBytes(buf.AsSpan(off), (int)(p.ts == 0 ? -1 : p.ts)); off += 4;
        BitConverter.TryWriteBytes(buf.AsSpan(off), p.net); off += 4;
    }
    return Results.File(buf, "application/octet-stream");
});

app.MapGet("/api/tracks/{id}/nets", (string id, TrackStore tracks) =>
{
    var track = tracks.Get(id);
    if (track is null) return Results.NotFound();
    return Results.Ok(tracks.GetNets(track));
});

// All points (for the heatmap), decimated to a limit.
app.MapGet("/api/map/points", (int? limit, TrackStore tracks, SettingsStore store) =>
{
    var max = limit ?? store.Get().Map.PointLimit;
    var all = new List<(double lat, double lon, long ts, int net)>();
    foreach (var t in tracks.All)
        all.AddRange(tracks.GetPoints(t));

    var step = all.Count > max ? (int)Math.Ceiling(all.Count / (double)max) : 1;
    var buf = new byte[8 + (all.Count / step + 1) * 16];
    "PTS1"u8.CopyTo(buf);
    var count = 0;
    var off = 8;
    for (var i = 0; i < all.Count; i += step)
    {
        var p = all[i];
        BitConverter.TryWriteBytes(buf.AsSpan(off), (float)p.lat); off += 4;
        BitConverter.TryWriteBytes(buf.AsSpan(off), (float)p.lon); off += 4;
        BitConverter.TryWriteBytes(buf.AsSpan(off), (int)(p.ts == 0 ? -1 : p.ts)); off += 4;
        BitConverter.TryWriteBytes(buf.AsSpan(off), p.net); off += 4;
        count++;
    }
    Array.Resize(ref buf, 8 + count * 16);
    BitConverter.TryWriteBytes(buf.AsSpan(4), count);
    return Results.File(buf, "application/octet-stream");
});

app.MapGet("/api/stats", (TrackStore tracks, UploadQueue queue) =>
{
    var list = tracks.All;
    var uploads = list.SelectMany(t => t.Uploads.Values).ToList();
    return Results.Ok(new
    {
        Tracks = list.Count,
        Points = list.Sum(t => t.PointCount),
        Rows = list.Sum(t => t.RowCount),
        Cells = list.Sum(t => t.CellCount),
        Bytes = list.Sum(t => t.SourceBytes),
        Uploads = uploads.Count(u => u.Status == UploadStatus.Success),
        Failed = uploads.Count(u => u.Status == UploadStatus.Failed),
        RateLimited = uploads.Count(u => u.Status == UploadStatus.RateLimited),
        Skipped = uploads.Count(u => u.Status == UploadStatus.Skipped),
        Running = queue.Current?.Running ?? false
    });
});

// ------------------------------------------------------------------ Upload

app.MapPost("/api/upload", (UploadJobRequest req, UploadQueue queue) =>
{
    if (req.Targets.Length == 0) return Results.BadRequest(new { error = "kein Ziel gewaehlt" });
    var started = queue.Start(req);
    return started
        ? Results.Ok(new { ok = true, job = queue.Current })
        : Results.Conflict(new { error = "es laeuft bereits ein Auftrag" });
});

app.MapGet("/api/upload/status", (UploadQueue queue) => Results.Ok(new
{
    Current = queue.Current,
    History = queue.History.Take(10).Select(h => new
    {
        h.Id,
        h.StartedAt,
        h.FinishedAt,
        h.Running,
        h.Total,
        h.Done,
        h.Bytes,
        h.Message,
        Items = h.Items
    }).ToList(),
    Log = queue.Log.TakeLast(120)
}));

app.MapFallbackToFile("index.html");

// Auto import on start (optional).
var settings = app.Services.GetRequiredService<SettingsStore>();
var tracks = app.Services.GetRequiredService<TrackStore>();
if (settings.Get().AutoImportOnStart)
{
    _ = Task.Run(async () =>
    {
        await Task.Delay(1500);
        try
        {
            var cfg = settings.Get();
            var notes = new List<string>();
            var res = new ImportResult();
            foreach (var folder in cfg.CsvFolders)
            {
                var r = tracks.ImportFolder(folder, cfg.DeleteCsvAfterImport, notes);
                res.Imported += r.Imported;
                res.Skipped += r.Skipped;
                res.Failed += r.Failed;
                res.Deleted += r.Deleted;
            }
            if (res.Imported > 0)
                Console.WriteLine($"Auto-Import: {res.Imported} Tracks importiert, {res.Deleted} CSV geloescht.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Auto-Import fehlgeschlagen: " + ex.Message);
        }
    });
}

// ------------------------------------------------------------- converter
// Reads a .jsonl/.ndjson file (one JSON object per line), maps it onto the
// canonical observations and either hands the converted file back or imports
// it as a track and starts a regular upload job for it.
app.MapPost("/api/convert", async (HttpContext http, HttpRequest request, TrackStore tracks, UploadQueue queue, SettingsStore settings) =>
{
    if (!request.HasFormContentType) return Results.BadRequest(new { error = "kein multipart-Formular" });

    var form = await request.ReadFormAsync();
    var file = form.Files.FirstOrDefault();
    if (file is null || file.Length == 0) return Results.BadRequest(new { error = "keine Datei" });

    var mode = form["mode"].ToString();          // "download" (default) | "upload"
    var format = form["format"].ToString();      // payload format for download
    var target = form["target"].ToString();      // upload target for mode=upload

    // ---- read the input (plain or gzipped)
    string text;
    try
    {
        using var src = file.OpenReadStream();
        if (file.FileName.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            using var gz = new System.IO.Compression.GZipStream(src, System.IO.Compression.CompressionMode.Decompress);
            using var sr = new StreamReader(gz, System.Text.Encoding.UTF8);
            text = await sr.ReadToEndAsync();
        }
        else
        {
            using var sr = new StreamReader(src, System.Text.Encoding.UTF8);
            text = await sr.ReadToEndAsync();
        }
    }
    catch (Exception ex) { return Results.BadRequest(new { error = "Datei nicht lesbar: " + ex.Message }); }

    var parsed = JsonlReader.Parse(text);
    if (parsed.Observations.Count == 0)
        return Results.BadRequest(new { error = string.IsNullOrWhiteSpace(parsed.Note) ? "keine verwertbaren Zeilen" : parsed.Note });

    var baseName = Path.GetFileNameWithoutExtension(file.FileName);
    if (baseName.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase) ||
        baseName.EndsWith(".ndjson", StringComparison.OrdinalIgnoreCase) ||
        baseName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        baseName = baseName[..baseName.LastIndexOf('.')];
    if (string.IsNullOrWhiteSpace(baseName)) baseName = "converted";

    // ---- download: build the payload in the requested format
    if (!string.Equals(mode, "upload", StringComparison.OrdinalIgnoreCase))
    {
        if (string.IsNullOrWhiteSpace(format)) format = "Wigle16";
        var (payload, contentType, ext) = format switch
        {
            "Wigle1"   => (PayloadWriter.WriteWigle1(parsed.Observations), "text/csv", "csv"),
            "CellId"   => (PayloadWriter.WriteCellId(parsed.Observations), "text/csv", "csv"),
            "BeaconDb" => (PayloadWriter.BuildBeaconDb(parsed.Observations), "application/json", "json"),
            "Thugs"    => (PayloadWriter.BuildThugs(parsed.Observations), "application/json", "json"),
            "Wdm"      => (PayloadWriter.BuildWdm(parsed.Observations, settings.GetOption("wdm", "deviceId", "wardrive-hub")), "application/json", "json"),
            "Wdcc"     => (PayloadWriter.BuildWdcc(parsed.Observations), "application/json", "json"),
            _          => (PayloadWriter.WriteWigle16(parsed.Observations), "text/csv", "csv"),
        };
        var name = $"{baseName}-{format.ToLowerInvariant()}.{ext}";
        http.Response.Headers.ContentDisposition = $"attachment; filename=\"{name}\"";
        // UTF8Encoding(false): no BOM, the 4th argument of Results.Text is the status code
        return Results.Text(payload, contentType, new System.Text.UTF8Encoding(false));
    }

    // ---- upload: import as a track, then start a normal job
    if (string.IsNullOrWhiteSpace(target))
        return Results.BadRequest(new { error = "kein Ziel gewaehlt" });

    var trackName = $"{baseName}-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
    var tmp = Path.Combine(AppPaths.ConvertedDir, "jsonl", trackName + ".csv");
    Directory.CreateDirectory(Path.GetDirectoryName(tmp)!);
    try
    {
        await File.WriteAllTextAsync(tmp, PayloadWriter.WriteWigle16(parsed.Observations), System.Text.Encoding.UTF8);
        var (track, _) = tracks.ImportFile(tmp);
        if (track is null) return Results.BadRequest(new { error = "Track konnte nicht angelegt werden" });

        var started = queue.Start(new UploadJobRequest
        {
            Targets = [target],
            TrackIds = [track.Id],
            Kind = DataKind.Wardrive,
            Mode = "upload",
        });
        return started
            ? Results.Ok(new { ok = true, trackId = track.Id, rows = parsed.Observations.Count, note = parsed.Note, job = queue.Current })
            : Results.Conflict(new { error = "es laeuft bereits ein Auftrag" });
    }
    catch (Exception ex) { return Results.BadRequest(new { error = ex.Message }); }
    finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
});

app.Run();
