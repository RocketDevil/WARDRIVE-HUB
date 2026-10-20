using System.Text.Json;

namespace WardriveHub.Services;

/// <summary>
/// Alle Pfade des Projekts.
///
/// Wichtig fuer Updates: die Laufzeitdaten (config.json, Tracks, Budget, Credits)
/// liegen NICHT neben dem Programm, sondern in
/// <c>%APPDATA%\WardriveHub\</c>. Ein Update ersetzt naemlich nur den
/// Programmordner - die Daten bleiben unberuehrt.
///
/// Fuer USB-Sticks: legt man neben der Exe eine Datei <c>portable.dat</c> an,
/// liegen die Daten wieder im Ordner <c>data\</c> daneben.
/// </summary>
public static class AppPaths
{
    private static readonly Lazy<string> _root = new(ResolveRoot);
    private static readonly Lazy<string> _data = new(ResolveData);

    /// <summary>Der Programmordner (enthält Exe, wwwroot, Lib).</summary>
    public static string Root => _root.Value;

    /// <summary>Der Datenordner (bleibt bei Updates erhalten).</summary>
    public static string Data => _data.Value;

    public static bool Portable => File.Exists(Path.Combine(Root, "portable.dat"));

    public static string TracksDir => Path.Combine(Data, "tracks");
    public static string ConvertedDir => Path.Combine(Data, "converted");
    public static string ConfigFile => Path.Combine(Data, "config.json");
    public static string LogFile => Path.Combine(Data, "hub.log");
    public static string FirmwareDir => Path.Combine(Data, "firmware");
    public static string BudgetFile => Path.Combine(Data, "budget.json");
    public static string SentFile => Path.Combine(Data, "sent.json");

    public static void EnsureAll()
    {
        Directory.CreateDirectory(Data);
        Directory.CreateDirectory(TracksDir);
        Directory.CreateDirectory(ConvertedDir);
    }

    private static string ResolveRoot()
    {
        var env = Environment.GetEnvironmentVariable("WARDROVE_HUB_ROOT");
        if (!string.IsNullOrWhiteSpace(env) && Directory.Exists(env))
            return env;

        var baseDir = AppContext.BaseDirectory;

        // Veroeffentlichte App: Exe und wwwroot liegen zusammen - das ist der
        // Programmordner. (Vor dieser Pruefung waere die Suche nach der
        // csproj im Elternordner gelandet - z.B. release\WardriveHub.)
        if (Directory.Exists(Path.Combine(baseDir, "wwwroot")) &&
            (File.Exists(Path.Combine(baseDir, "wardrive-hub.exe")) ||
             File.Exists(Path.Combine(baseDir, "wardrive-hub.dll"))))
            return baseDir;

        // Entwicklung: vom Build-Output (bin\Release\net8.0) hochlaufen bis zur
        // Projektwurzel - dort liegen csproj und wwwroot.
        var dir = new DirectoryInfo(baseDir);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "wardrive-hub.csproj")) &&
                Directory.Exists(Path.Combine(dir.FullName, "wwwroot")))
                return dir.FullName;
            dir = dir.Parent;
        }

        // Veroeffentlichte App ohne passende Exe-Datei: neben der Exe bleiben.
        if (Directory.Exists(Path.Combine(baseDir, "wwwroot")))
            return baseDir;

        return Environment.CurrentDirectory;
    }

    private static string ResolveData()
    {
        // Ausdruecklicher Datenpfad (z.B. auf einem anderen Laufwerk).
        var forced = Environment.GetEnvironmentVariable("WARDROVE_HUB_DATA");
        if (!string.IsNullOrWhiteSpace(forced))
        {
            try { Directory.CreateDirectory(forced); return forced; }
            catch { }
        }

        var local = Path.Combine(Root, "data");

        // Portable Modus (Datei neben der Exe)
        if (File.Exists(Path.Combine(Root, "portable.dat")))
            return local;

        var appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(appdata))
            appdata = Path.Combine(Root, "data");
        var target = Path.Combine(appdata, "WardriveHub");

        // Umzug: ein lokaler data-Ordner wandert beim ersten Start nach %APPDATA%.
        try
        {
            if (!Directory.Exists(target) && Directory.Exists(local) &&
                Directory.EnumerateFileSystemEntries(local).Any())
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                CopyDir(local, target);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("data migration failed: " + ex.Message);
        }

        return target;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: true);
        foreach (var dir in Directory.EnumerateDirectories(from))
            CopyDir(dir, Path.Combine(to, Path.GetFileName(dir)));
    }

    /// <summary>Version der Anwendung (aus der Assembly).</summary>
    public static string Version =>
        typeof(AppPaths).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>Kurzer Info-Block fuer die Oberflaeche.</summary>
    public static object Info() => new
    {
        version = Version,
        dataPath = Data,
        portable = Portable,
        programPath = Root
    };
}
