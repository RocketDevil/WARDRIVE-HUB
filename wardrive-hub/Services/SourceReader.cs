using System.Diagnostics;
using System.Text;

namespace WardriveHub.Services;

/// <summary>Liest Daten aus URL, Datei oder seriellem Port.</summary>
public static class SourceReader
{
    // SerialPort gibt es in .NET 8 nur als NuGet-Paket - PowerShell 5.1 hat es
    // eingebaut, also lesen wir die Konsole ueber PowerShell aus.
    private const string SerialScript = @"
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$port = $args[0]
$baud = [int]$args[1]
$secs = [int]$args[2]
$p = New-Object System.IO.Ports.SerialPort $port, $baud
$p.ReadTimeout = 500
$p.DtrEnable = $false
$p.RtsEnable = $false
$p.Encoding = [System.Text.Encoding]::UTF8
$sb = New-Object System.Text.StringBuilder
try {
  $p.Open()
  $end = (Get-Date).AddSeconds($secs)
  while ((Get-Date) -lt $end) {
    try {
      $line = $p.ReadLine()
      if ($line) { [void]$sb.AppendLine($line) }
    } catch { }
  }
} finally {
  try { $p.Close(); $p.Dispose() } catch { }
}
[Console]::Write($sb.ToString())
";

    public static async Task<string?> ReadUrlAsync(string url, int timeoutSec = 20)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSec) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "wardrive-hub/1.0");
            var resp = await client.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadAsStringAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("url read failed: " + ex.Message);
            return null;
        }
    }

    public static string? ReadFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try { return File.ReadAllText(path); }
        catch (Exception ex)
        {
            Console.Error.WriteLine("file read failed: " + ex.Message);
            return null;
        }
    }

    /// <summary>Liest <paramref name="seconds"/> Sekunden Text von einem COM-Port.</summary>
    public static string? ReadSerial(string port, int baud, int seconds = 8)
    {
        if (string.IsNullOrWhiteSpace(port)) return null;
        try
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(SerialScript);
            psi.ArgumentList.Add(port);
            psi.ArgumentList.Add((baud <= 0 ? 115_200 : baud).ToString());
            psi.ArgumentList.Add(Math.Clamp(seconds, 1, 60).ToString());

            using var proc = Process.Start(psi);
            if (proc is null) return null;

            var stdout = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit((seconds + 10) * 1000);
            return stdout;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("serial read failed: " + ex.Message);
            return null;
        }
    }
}
