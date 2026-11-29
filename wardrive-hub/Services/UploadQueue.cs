namespace WardriveHub.Services;

using WardriveHub.Models;

public sealed class LogLine
{
    public DateTimeOffset Ts { get; set; } = DateTimeOffset.Now;
    public string Level { get; set; } = "info";
    public string Text { get; set; } = "";
}

/// <summary>
/// Processes upload jobs in the background.
/// The converter (payload creation) runs in the background as well,
/// so that the UI does not block.
/// </summary>
public sealed class UploadQueue
{
    private readonly SettingsStore _settings;
    private readonly TrackStore _tracks;
    private readonly TargetUploader _uploader;
    private readonly BudgetTracker _budget;
    private readonly LiveState _live;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<UploadJob> _history = new();

    public UploadQueue(SettingsStore settings, TrackStore tracks, TargetUploader uploader,
        BudgetTracker budget, LiveState live)
    {
        _settings = settings;
        _tracks = tracks;
        _uploader = uploader;
        _budget = budget;
        _live = live;
    }

    public BudgetTracker Budget => _budget;

    public UploadJob? Current { get; private set; }
    public List<LogLine> Log { get; } = new();
    public IReadOnlyList<UploadJob> History => _history.ToList();

    private void Write(string text, string level = "info")
    {
        lock (Log)
        {
            Log.Add(new LogLine { Text = text, Level = level });
            if (Log.Count > 500) Log.RemoveRange(0, Log.Count - 500);
        }
    }

    public bool Start(UploadJobRequest request)
    {
        if (!_gate.Wait(0)) return false;

        var kinds = request.Kinds is { Length: > 0 }
            ? request.Kinds.Distinct().ToArray()
            : new[] { request.Kind };

        var specs = TargetRegistry.All()
            .Where(t => request.Targets.Contains(t.Id))
            .Where(t => !t.Unavailable)
            .ToList();

        var trackIds = request.TrackIds.ToList();
        if (kinds.Contains(DataKind.Wardrive) && (trackIds.Count == 0 || trackIds.Contains("*")))
            trackIds = _tracks.All.Select(t => t.Id).ToList();

        var tracks = trackIds.Select(_tracks.Get).Where(t => t is not null).Cast<TrackInfo>().ToList();

        var job = new UploadJob
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            StartedAt = DateTimeOffset.Now,
            Running = true,
            Kind = kinds[0],
            Kinds = kinds,
            FavoriteId = request.FavoriteId
        };

        // Each target gets exactly the data that fits its data kind.
        foreach (var kind in kinds)
        {
            foreach (var spec in specs.Where(s => s.Kinds.Contains(kind)))
            {
                if (kind == DataKind.Wardrive)
                {
                    foreach (var track in tracks)
                        job.Items.Add(new UploadJobItem
                        {
                            TrackId = track.Id,
                            TrackName = track.Name,
                            Target = spec.Name,
                            Kind = kind,
                            Status = UploadStatus.Pending
                        });
                }
                else
                {
                    job.Items.Add(new UploadJobItem
                    {
                        TrackId = "",
                        TrackName = kind.Label(),
                        Target = spec.Name,
                        Kind = kind,
                        Status = UploadStatus.Pending
                    });
                }
            }
        }
        job.Total = job.Items.Count;

        Current = job;
        _history.Insert(0, job);
        if (_history.Count > 20) _history.RemoveAt(_history.Count - 1);

        Write($"=== Auftrag {job.Id} gestartet: {job.Items.Count} Schritte ({string.Join(", ", kinds.Select(k => k.Label()))}) ===");

        _ = Task.Run(async () =>
        {
            try
            {
                await RunAsync(job, specs, tracks, request);
            }
            catch (Exception ex)
            {
                job.Message = ex.Message;
                Write("Auftrag abgebrochen: " + ex.Message, "error");
            }
            finally
            {
                job.Running = false;
                job.FinishedAt = DateTimeOffset.Now;
                // Upload-Zustaende sofort auf die Platte: sonst waeren sie bei
                // einem Absturz weg und der naechste Lauf waehlte alles nochmal.
                try { _tracks.Save(); } catch { }
                _gate.Release();
                Write($"=== Auftrag {job.Id} beendet ===");
            }
        });

        return true;
    }

    private async Task RunAsync(UploadJob job, List<TargetSpec> specs, List<TrackInfo> tracks,
        UploadJobRequest request)
    {
        var convertOnly = string.Equals(request.Mode, "convert", StringComparison.OrdinalIgnoreCase);

        foreach (var item in job.Items)
        {
            var spec = specs.FirstOrDefault(s => s.Name == item.Target);
            if (spec is null) continue;

            if (!_settings.IsEnabled(spec.Id))
            {
                item.Status = UploadStatus.Skipped;
                item.Message = "Ziel ist in den Einstellungen deaktiviert";
                continue;
            }

            if (!convertOnly && !spec.NoAuth && NeedsCredential(spec) && string.IsNullOrWhiteSpace(FirstSecret(spec)))
            {
                item.Status = UploadStatus.Skipped;
                item.Message = "Keine Credentials hinterlegt";
                Write($"[{spec.Name}] uebersprungen - keine Credentials", "warn");
                continue;
            }

            if (BudgetReached(spec, out var reason))
            {
                item.Status = UploadStatus.Skipped;
                item.Message = reason;
                Write($"[{spec.Name}] {reason}", "warn");
                continue;
            }

            item.Status = UploadStatus.Running;
            item.StartedAt = DateTimeOffset.Now;
            job.CurrentItem = $"{spec.Name} <- {item.TrackName}";
            job.Done++;

            try
            {
                if (item.Kind == DataKind.Wardrive)
                {
                    var track = tracks.FirstOrDefault(t => t.Id == item.TrackId);
                    if (track is null)
                    {
                        item.Status = UploadStatus.Skipped;
                        item.Message = "Track nicht gefunden";
                        continue;
                    }

                    if (convertOnly)
                    {
                        var prep = _uploader.Prepare(spec, track);
                        item.Status = UploadStatus.Success;
                        item.Message = $"konvertiert: {prep.Files} Datei(en), {prep.Bytes / 1024} KB (nicht gesendet)";
                        item.Files = prep.Files;
                        item.Bytes = prep.Bytes;
                        job.Bytes += prep.Bytes;
                        Write($"[{spec.Name}] {track.Name}: {item.Message}", "ok");
                    }
                    else
                    {
                        var res = await _uploader.UploadAsync(spec, track, msg => Write(msg));
                        // 429 = der Server bremst, kein Fehler. "duplicate_upload"
                        // = die Datei liegt schon auf dem Server, auch kein Fehler.
                        // Die Meldungen enthalten die eindeutigen Phrasen.
                        var status = res.Ok ? UploadStatus.Success
                            : res.Message.Contains("429 Limit erreicht", StringComparison.Ordinal) ? UploadStatus.RateLimited
                            : res.Message.Contains("duplicate_upload", StringComparison.Ordinal) ? UploadStatus.Skipped
                            : UploadStatus.Failed;
                        item.Status = status;
                        item.Message = res.Message;
                        item.Files = res.Files;
                        item.Bytes = res.Bytes;
                        job.Bytes += res.Bytes;
                        job.BytesToday += res.Bytes;
                        _budget.Add(spec.Scope, res.Bytes);

                        var state = track.Uploads.GetValueOrDefault(spec.Id) ?? new TargetUploadState();
                        state.Status = status;
                        state.At = DateTimeOffset.Now;
                        state.Message = Truncate(res.Message, 400);
                        state.Files = res.Files;
                        state.Bytes = res.Bytes;
                        track.Uploads[spec.Id] = state;

                        if (res.Ok && (request.DeleteSourceCsv || _settings.Get().DeleteCsvAfterUpload))
                            TryDeleteSource(track);
                    }
                }
                else
                {
                    // ADS-B and Mesh: the current source goes to the target.
                    // If the scan is older than 60 s, it is refreshed first.
                    _live.EnsureFresh(item.Kind);

                    if (convertOnly)
                    {
                        var prep = _uploader.PrepareSource(spec, item.Kind);
                        item.Status = UploadStatus.Success;
                        item.Message = $"konvertiert: {prep.Files} Datei(en), {prep.Bytes / 1024} KB (nicht gesendet)";
                        item.Files = prep.Files;
                        item.Bytes = prep.Bytes;
                        job.Bytes += prep.Bytes;
                        Write($"[{spec.Name}] {item.Kind.Label()}: {item.Message}", "ok");
                    }
                    else
                    {
                        var res = await _uploader.UploadSourceAsync(spec, item.Kind, msg => Write(msg));
                        item.Status = res.Ok ? UploadStatus.Success : UploadStatus.Failed;
                        item.Message = res.Message;
                        item.Files = res.Files;
                        item.Bytes = res.Bytes;
                        job.Bytes += res.Bytes;
                        job.BytesToday += res.Bytes;
                        _budget.Add(spec.Scope, res.Bytes);
                    }
                }
            }
            catch (Exception ex)
            {
                item.Status = UploadStatus.Failed;
                item.Message = ex.Message;
                Write($"[{spec.Name}] {item.TrackName}: {ex.Message}", "error");
            }
            finally
            {
                item.FinishedAt = DateTimeOffset.Now;
            }
        }
    }
    private async Task RunSourceAsync(UploadJob job, List<TargetSpec> specs, UploadJobRequest request)
    {
        foreach (var spec in specs)
        {
            var item = job.Items.FirstOrDefault(i => i.Target == spec.Name);
            if (item is null) continue;

            if (!_settings.IsEnabled(spec.Id))
            {
                item.Status = UploadStatus.Skipped;
                item.Message = "Ziel ist in den Einstellungen deaktiviert";
                continue;
            }

            var scopeKey = _settings.GetSecret(spec.Scope, "apiKey");
            if (!spec.NoAuth && string.IsNullOrWhiteSpace(scopeKey))
            {
                item.Status = UploadStatus.Skipped;
                item.Message = $"Kein API-Key fuer '{spec.Scope}' hinterlegt";
                Write($"[{spec.Name}] uebersprungen - kein Key im Bereich '{spec.Scope}'", "warn");
                continue;
            }

            item.Status = UploadStatus.Running;
            item.StartedAt = DateTimeOffset.Now;
            job.CurrentItem = $"{spec.Name} <- {request.Kind.Label()}";
            job.Done++;

            if (BudgetReached(spec, out var reason))
            {
                item.Status = UploadStatus.Skipped;
                item.Message = reason;
                Write($"[{spec.Name}] {reason}", "warn");
                continue;
            }

            try
            {
                var res = await _uploader.UploadSourceAsync(spec, request.Kind, msg => Write(msg));
                item.Status = res.Ok ? UploadStatus.Success : UploadStatus.Failed;
                item.Message = res.Message;
                item.Files = res.Files;
                item.Bytes = res.Bytes;
                job.Bytes += res.Bytes;
                job.BytesToday += res.Bytes;
                _budget.Add(spec.Scope, res.Bytes);
            }
            catch (Exception ex)
            {
                item.Status = UploadStatus.Failed;
                item.Message = ex.Message;
                Write($"[{spec.Name}] {ex.Message}", "error");
            }
            finally
            {
                item.FinishedAt = DateTimeOffset.Now;
            }
        }
    }

    /// <summary>
    /// Is the daily budget for this account already used up?
    /// Counted per account (scope) and UTC day, stored in data\budget.json.
    /// </summary>
    private bool BudgetReached(TargetSpec spec, out string reason)
    {
        var budgetMb = _uploader.DayBudgetMb(spec);
        var used = _budget.Used(spec.Scope);
        var limit = _budget.LimitBytes(budgetMb);
        if (used < limit)
        {
            reason = "";
            return false;
        }
        reason = $"Tageslimit erreicht: {used / 1024 / 1024} von {budgetMb} MB fuer '{spec.Scope}' (UTC-Tag)";
        return true;
    }

    private static bool NeedsCredential(TargetSpec spec) =>        spec.Credentials.Count > 0 && spec.Credentials.Any(c => c.Secret);

    private string? FirstSecret(TargetSpec spec)
    {
        foreach (var c in spec.Credentials.Where(c => c.Secret))
        {
            var v = _settings.GetSecret(spec.Id, c.Key);
            if (!string.IsNullOrWhiteSpace(v)) return v;
        }
        return null;
    }

    private void TryDeleteSource(TrackInfo track)
    {
        try
        {
            if (string.IsNullOrEmpty(track.SourcePath)) return;
            if (!File.Exists(track.SourcePath)) return;
            File.Delete(track.SourcePath);
            track.SourceStillExists = false;
            Write($"Original-CSV geloescht: {track.SourceFile}", "ok");
        }
        catch (Exception ex)
        {
            Write($"Original-CSV konnte nicht geloescht werden: {ex.Message}", "warn");
        }
    }

    private static string Truncate(string s, int max) =>
        string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s[..max] + " ...");
}
