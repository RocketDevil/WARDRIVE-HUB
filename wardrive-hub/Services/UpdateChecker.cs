using System.Text.Json;

namespace WardriveHub.Services;

/// <summary>
/// Prueft, ob eine neuere Version verfuegbar ist.
///
/// Die Versionsdatei liegt beim Anbieter (z.B. raw.githubusercontent.com) und
/// sieht so aus:
/// <code>
/// {
///   "version": "1.2.0",
///   "url": "https://.../WardriveHub-1.2.0.zip",
///   "notes": "Was sich geaendert hat"
/// }
/// </code>
/// Geprueft wird serverseitig, damit der Browser keine CORS-Probleme bekommt.
/// </summary>
public sealed class UpdateChecker
{
    private readonly SettingsStore _settings;
    private readonly HttpClient _http;

    private DateTimeOffset _checkedAt = DateTimeOffset.MinValue;
    private UpdateResult? _cached;

    public UpdateChecker(SettingsStore settings)
    {
        _settings = settings;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "wardrive-hub/" + AppPaths.Version);
    }

    public sealed class UpdateResult
    {
        public bool Available { get; set; }
        public string Current { get; set; } = "";
        public string Latest { get; set; } = "";
        public string Url { get; set; } = "";
        public string Notes { get; set; } = "";
        public string Error { get; set; } = "";
        public string CheckedUrl { get; set; } = "";
    }

    public async Task<UpdateResult> CheckAsync(bool force = false, CancellationToken ct = default)
    {
        var url = _settings.Get().UpdateUrl?.Trim() ?? "";
        var current = AppPaths.Version;

        if (url.Length == 0)
            return new UpdateResult { Current = current, Latest = current };

        // 10 Minuten cachen, damit jeder Seitenaufruf nicht neu fragt.
        if (!force && _cached is not null && (DateTimeOffset.Now - _checkedAt).TotalMinutes < 10)
            return _cached;

        var result = new UpdateResult { Current = current, Latest = current, CheckedUrl = url };
        try
        {
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                result.Error = $"HTTP {(int)resp.StatusCode}";
            }
            else
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                var latest = root.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "";
                result.Latest = latest.Length > 0 ? latest : current;
                if (root.TryGetProperty("url", out var u)) result.Url = u.GetString() ?? "";
                if (root.TryGetProperty("notes", out var n)) result.Notes = n.GetString() ?? "";
                result.Available = Compare(result.Latest, current) > 0;
            }
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
        }

        _cached = result;
        _checkedAt = DateTimeOffset.Now;
        return result;
    }

    /// <summary>Vergleicht zwei Punktversionen: 1 > 0.9, 1.2 > 1.10 ist falsch.</summary>
    public static int Compare(string a, string b)
    {
        var pa = a.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var v) ? v : 0).ToArray();
        var pb = b.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var v) ? v : 0).ToArray();
        for (var i = 0; i < Math.Max(pa.Length, pb.Length); i++)
        {
            var va = i < pa.Length ? pa[i] : 0;
            var vb = i < pb.Length ? pb[i] : 0;
            if (va != vb) return va.CompareTo(vb);
        }
        return 0;
    }

    /// <summary>
    /// Laedt die neue Version herunter, entpackt sie und schreibt ein Skript,
    /// das die Dateien im Programmordner ersetzt und den Hub neu startet.
    /// Gibt den Pfad des Skripts zurueck.
    /// </summary>
    public async Task<string?> StageAsync(UpdateResult info, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(info.Url)) return null;

        var work = Path.Combine(AppPaths.Data, "update");
        Directory.CreateDirectory(work);
        var zip = Path.Combine(work, "update.zip");

        using (var resp = await _http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException($"Download fehlgeschlagen: HTTP {(int)resp.StatusCode}");
            await using var fs = File.Create(zip);
            await resp.Content.CopyToAsync(fs, ct);
        }

        var stage = Path.Combine(work, "stage");
        if (Directory.Exists(stage)) Directory.Delete(stage, true);
        System.IO.Compression.ZipFile.ExtractToDirectory(zip, stage);

        // Liegt in der ZIP genau ein Ordner, wird dessen Inhalt verwendet.
        var entries = Directory.GetFileSystemEntries(stage);
        var src = entries.Length == 1 && Directory.Exists(entries[0]) ? entries[0] : stage;

        var appDir = AppPaths.Root;
        var exe = Environment.ProcessPath ?? Path.Combine(appDir, "wardrive-hub.exe");
        var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1)
            .Where(a => !a.StartsWith("ContentRoot=")));

        var cmd = Path.Combine(work, "apply-update.cmd");
        File.WriteAllText(cmd, string.Join("\r\n", new[]
        {
            "@echo off",
            "title Wardrive Hub - Update",
            "echo.",
            "echo   Wardrive Hub wird aktualisiert und neu gestartet ...",
            "echo.",
            ":wait",
            "timeout /t 1 /nobreak >nul",
            $"tasklist /fi \"PID eq {Environment.ProcessId}\" 2>nul | find \"{Environment.ProcessId}\" >nul && goto wait",
            $"xcopy /E /I /Y /Q \"{src}\\*\" \"{appDir}\" >nul",
            $"start \"\" \"{exe}\" {args}",
            "del /q \"" + zip + "\" >nul 2>&1",
            "exit /b 0",
            ""
        }));

        return cmd;
    }
}
