using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace WardriveHub.Services;

using WardriveHub.Models;

/// <summary>
/// Erkennt COM-Ports unter Windows inklusive USB VID/PID und Chip-Hinweis.
/// Wird per CIM abgefragt - kein Treiber, keine Zusatzpakete noetig.
/// </summary>
public static class PortScanner
{
    private const string Script = @"
$ErrorActionPreference = 'SilentlyContinue'
$out = @()

# PnP-Portklasse - funktioniert auch bei Geraeten, die WMM als 'Unknown' fuehrt
$devs = Get-PnpDevice -Class Ports -ErrorAction SilentlyContinue
foreach ($d in $devs) {
  $fname = $d.FriendlyName
  $port = ''
  if ($fname -match '\((COM\d+)\)') { $port = $Matches[1] }
  if (-not $port) { continue }
  $iid = $d.InstanceId
  $usbVid = ''; $usbPid = ''
  if ($iid -match 'VID_([0-9A-Fa-f]{4})') { $usbVid = $Matches[1].ToUpper() }
  if ($iid -match 'PID_([0-9A-Fa-f]{4})') { $usbPid = $Matches[1].ToUpper() }
  $out += [pscustomobject]@{
    port = $port
    name = $fname
    pnp  = $iid
    vid  = $usbVid
    pid  = $usbPid
  }
}

# Zusaetzlich WMI - deckt Ports ab, die nicht in der PnP-Klasse auftauchen
$ser = Get-CimInstance Win32_SerialPort -ErrorAction SilentlyContinue
foreach ($p in $ser) {
  $pnp = $p.PNPDeviceID
  if (-not $pnp) { $pnp = $p.DeviceID }
  $usbVid = ''; $usbPid = ''
  if ($pnp -match 'VID_([0-9A-Fa-f]{4})') { $usbVid = $Matches[1].ToUpper() }
  if ($pnp -match 'PID_([0-9A-Fa-f]{4})') { $usbPid = $Matches[1].ToUpper() }
  $out += [pscustomobject]@{
    port = $p.DeviceID
    name = $p.Name
    pnp  = $pnp
    vid  = $usbVid
    pid  = $usbPid
  }
}

$out | Sort-Object port -Unique | ConvertTo-Json -Compress
";

    public static List<SerialPortInfo> Scan()
    {
        var result = new List<SerialPortInfo>();
        var seenPorts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
            psi.ArgumentList.Add(Script);

            using var proc = Process.Start(psi);
            if (proc is null) return result;

            var stdout = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(15_000);

            var text = stdout.Trim();
            if (text.Length == 0) return result;

            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var items = root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray().ToList()
                : new List<JsonElement> { root };

            foreach (var el in items)
            {
                var port = GetStr(el, "port");
                if (port.Length == 0) continue;
                // manche Treiber melden den Namen statt der Port-Nummer
                var m = System.Text.RegularExpressions.Regex.Match(port, @"\((COM\d+)\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (m.Success) port = m.Groups[1].Value.ToUpperInvariant();
                if (seenPorts.Add(port) == false) continue;   // PnP und WMI liefern teils dieselben

                var vid = GetStr(el, "vid");
                var pid = GetStr(el, "pid");
                var (chip, hint) = Describe(vid, pid);

                result.Add(new SerialPortInfo
                {
                    Port = port,
                    Name = GetStr(el, "name"),
                    Description = GetStr(el, "name"),
                    Vid = vid,
                    Pid = pid,
                    Chip = chip,
                    Hint = hint,
                    MeshCandidate = IsMeshCandidate(vid, pid),
                    AdsbCandidate = IsAdsbCandidate(vid, pid)
                });
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("port scan failed: " + ex.Message);
        }

        result.Sort((a, b) => string.Compare(a.Port, b.Port, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    private static string GetStr(JsonElement el, string name)
    {
        if (el.ValueKind != JsonValueKind.Object) return "";
        return el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? ""
            : "";
    }

    private static (string Chip, string Hint) Describe(string vid, string pid)
    {
        var v = vid.ToUpperInvariant();
        var p = pid.ToUpperInvariant();

        if (v == "10C4") return ("CP210x (Silicon Labs)", "USB-UART-Bridge");
        if (v == "1A86") return (p == "55D4" ? "CH9102 (WCH)" : "CH340/CH341 (WCH)", "USB-UART-Bridge");
        if (v == "0403") return ("FTDI", "USB-UART-Bridge");
        if (v == "303A") return ("Espressif nativ (USB-Serial-JTAG)", "ESP32 direkt am USB");
        if (v == "239A") return ("Nordic nRF52", "nRF52 - UF2 oder DFU noetig");
        if (v == "2E8A") return ("Raspberry Pi", "RP2040/RP2350 - UF2 noetig");
        if (v == "1D50") return ("OpenMoko / Mayhem", "PortaPack-Konsole");
        if (v == "0483") return ("STMicro", "USB-UART-Bridge");
        if (v == "067B") return ("Prolific", "USB-UART-Bridge");
        return (v.Length > 0 ? "USB" : "?", "");
    }

    private static bool IsMeshCandidate(string vid, string pid)
    {
        var v = vid.ToUpperInvariant();
        return v is "10C4" or "1A86" or "303A" or "239A" or "2E8A" or "0403" or "1D50";
    }

    private static bool IsAdsbCandidate(string vid, string pid)
    {
        var v = vid.ToUpperInvariant();
        var p = pid.ToUpperInvariant();
        // RTL-SDR (0BDA) - der Traeger, Mayhem/PortaPack (1D50) - der Decoder.
        return v == "0BDA" || v == "1D50" || (v == "303A" && p is "1001" or "0002");
    }

    /// <summary>Listet alle seriellen Ports aus der Registry (kein Nuget-Paket noetig).</summary>
    public static List<string> SimplePorts()
    {
        var ports = new List<string>();
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
            if (key is not null)
            {
                foreach (var name in key.GetValueNames())
                {
                    var v = key.GetValue(name)?.ToString();
                    if (!string.IsNullOrWhiteSpace(v)) ports.Add(v.Trim());
                }
            }
        }
        catch { }

        if (ports.Count == 0)
        {
            // Reserve: "COM1" bis "COM20" - ein Gegencheck im Task-Manager.
            for (var i = 1; i <= 20; i++) ports.Add("COM" + i);
        }

        return ports.Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                     .ToList();
    }
}
