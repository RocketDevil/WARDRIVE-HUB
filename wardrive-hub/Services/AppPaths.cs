using System.Text.Json;

namespace WardriveHub.Services;

/// <summary>
/// All paths of the project.
///
/// Important for updates: the runtime data (config.json, tracks, budget, credits)
/// is NOT next to the program but in
/// <c>%APPDATA%\WardriveHub\</c>. An update only replaces the
/// program folder - the data stays untouched.
///
/// For USB sticks: put a file <c>portable.dat</c> next to the exe and
/// the data lives in the <c>data\</c> folder next to it again.
/// </summary>
public static class AppPaths
{
    private static readonly Lazy<string> _root = new(ResolveRoot);
    private static readonly Lazy<string> _data = new(ResolveData);

    /// <summary>The program folder (contains exe, wwwroot, lib).</summary>
    public static string Root => _root.Value;

    /// <summary>The data folder (survives updates).</summary>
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

        // Published app: exe and wwwroot lie together - that is the
        // program folder. (Before this check the search for the
        // csproj would have ended up in the parent - e.g. release\WardriveHub.)
        if (Directory.Exists(Path.Combine(baseDir, "wwwroot")) &&
            (File.Exists(Path.Combine(baseDir, "wardrive-hub.exe")) ||
             File.Exists(Path.Combine(baseDir, "wardrive-hub.dll"))))
            return baseDir;

        // Development: walk up from the build output (bin\Release\net8.0) to the
        // project root - there are csproj and wwwroot.
        var dir = new DirectoryInfo(baseDir);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "wardrive-hub.csproj")) &&
                Directory.Exists(Path.Combine(dir.FullName, "wwwroot")))
                return dir.FullName;
            dir = dir.Parent;
        }

        // Published app without a matching exe file: stay next to the exe.
        if (Directory.Exists(Path.Combine(baseDir, "wwwroot")))
            return baseDir;

        return Environment.CurrentDirectory;
    }

    private static string ResolveData()
    {
        // Explicit data path (e.g. on another drive).
        var forced = Environment.GetEnvironmentVariable("WARDROVE_HUB_DATA");
        if (!string.IsNullOrWhiteSpace(forced))
        {
            try { Directory.CreateDirectory(forced); return forced; }
            catch { }
        }

        var local = Path.Combine(Root, "data");

        // Portable mode (file next to the exe)
        if (File.Exists(Path.Combine(Root, "portable.dat")))
            return local;

        var appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(appdata))
            appdata = Path.Combine(Root, "data");
        var target = Path.Combine(appdata, "WardriveHub");

        // Move: a local data folder migrates to %APPDATA% on first start.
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

    /// <summary>Version of the application (from the assembly).</summary>
    public static string Version =>
        typeof(AppPaths).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>Short info block for the UI.</summary>
    public static object Info() => new
    {
        version = Version,
        dataPath = Data,
        portable = Portable,
        programPath = Root
    };
}
