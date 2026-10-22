using System.Text.Json;

namespace WardriveHub.Services;

/// <summary>
/// Checks whether a newer version is available.
///
/// The version file lies at the provider (e.g. raw.githubusercontent.com) and
/// looks like this:
/// <code>
/// {
///   "version": "1.2.0",
///   "url": "https://.../WardriveHub-1.2.0.zip",
///   "notes": "What has changed"
/// }
/// </code>
/// It is checked server side so that the browser runs into no CORS problems.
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

        // cache for 10 minutes so that every page load does not ask again.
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

    /// <summary>Compares two point versions: 1 &gt; 0.9, 1.2 &gt; 1.10 is wrong.</summary>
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
    /// Downloads the new version, unpacks it and writes a script
    /// that replaces the files in the program folder and restarts the hub.
    /// Returns the path of the script.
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

        // If the ZIP contains exactly one folder, its content is used.
        var entries = Directory.GetFileSystemEntries(stage);
        var src = entries.Length == 1 && Directory.Exists(entries[0]) ? entries[0] : stage;

        // Zielverzeichnis: dort liegen die Dateien der laufenden Anwendung.
        // Im Publish-Fall ist das der Programmordner, im Dev-Fall ("dotnet run")
        // der Build-Output - genau dort liegt die DLL, die gerade laeuft.
        // Sonst wuerde der Dev-Build sein eigenes Update nicht uebernehmen.
        var appDir = AppContext.BaseDirectory;

        // Startet die Anwendung ueber ihre eigene Exe, wird die direkt neu
        // gestartet. "dotnet run" startet dagegen ueber dotnet.exe - dann
        // nimmt die Apphost-Exe im selben Ordner.
        var exe = Environment.ProcessPath ?? "";
        if (!Path.GetFileName(exe).StartsWith("wardrive-hub", StringComparison.OrdinalIgnoreCase))
            exe = Path.Combine(appDir, "wardrive-hub.exe");
        var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1)
            .Where(a => !a.StartsWith("ContentRoot=")));

        var cmd = Path.Combine(work, "apply-update.cmd");

        // Der Neustart laeuft ueber wscript: damit startet der Hub
        // vollstaendig losgeloest von der Konsole des Update-Skripts.
        // Ein "start" im Batch stirbt, sobald die aufrufende Konsole
        // (dotnet run, IDE, Explorer) mit beendet wird.
        var vbs = Path.Combine(work, "restart.vbs");
        File.WriteAllText(vbs, string.Join("\r\n", new[]
        {
            "' Restarts the hub detached from the console of the update script.",
            "Dim sh, cmd",
            "Set sh = CreateObject(\"WScript.Shell\")",
            $"sh.CurrentDirectory = \"{appDir}\"",
            $"cmd = \"\"\"{exe}\"\" {args}\"",
            "sh.Run cmd, 0, False",
            ""
        }));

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
            // Alte Programmdateien komplett wegraeumen und neu befuellen.
            // Ein blosses Ueberschreiben mischt sonst die self-contained
            // Release-Dateien mit einem Dev-Build - die Kombination startet nicht.
            $"if exist \"{appDir}\\portable.dat\" move /y \"{appDir}\\portable.dat\" \"{work}\\portable.dat\" >nul 2>&1",
            $"for /d %%D in (\"{appDir}\\*\") do rd /s /q \"%%D\" >nul 2>&1",
            $"del /q \"{appDir}\\*\" >nul 2>&1",
            $"if exist \"{work}\\portable.dat\" move /y \"{work}\\portable.dat\" \"{appDir}\\portable.dat\" >nul 2>&1",
            $"xcopy /E /I /Y /Q \"{src}\\*\" \"{appDir}\" >nul",
            $"wscript.exe //nologo \"{vbs}\"",
            "del /q \"" + zip + "\" >nul 2>&1",
            "exit /b 0",
            ""
        }));

        return cmd;
    }
}
