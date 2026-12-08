<#
.SYNOPSIS
  Converts a .jsonl file (one JSON object per line) to Wigle 1.6 CSV and
  splits the result into parts (default: 9 MB / 180,000 rows).

.DESCRIPTION
  WDGWars and WiGLE expect the Wigle 1.6 CSV format. This script reads the
  .jsonl, maps the fields to the Wigle columns using an alias table and
  writes one or more ready-made CSV files that can be uploaded directly
  via drag & drop.

  Fields that cannot be found stay empty. Rows without GPS coordinates are
  counted and reported separately (WDGWars requires a position).

  .gz input files are read transparently.

.PARAMETER InputFile
  Path to the .jsonl file (or .ndjson / .jsonl.gz).

.PARAMETER MaxMB
  Maximum size per part in MB. Default 9 (WDGWars limit: 10 MiB).

.PARAMETER MaxRows
  Maximum rows per part. Default 180000 (WiGLE limit).

.PARAMETER OutDir
  Output folder. Default: the folder of the input file.

.EXAMPLE
  .\jsonl-zu-wigle.ps1 D:\data\scan.jsonl

.EXAMPLE
  .\jsonl-zu-wigle.ps1 D:\data\scan.jsonl -MaxMB 5
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$InputFile,

    [int]$MaxMB = 9,
    [int]$MaxRows = 180000,
    [string]$OutDir = ''
)

$ErrorActionPreference = 'Stop'

# ----------------------------------------------------------------- helpers

# ---------------------------------------------------------- field lookup
# One call per row for all fields: PowerShell function calls are expensive
# (parameter binding), so 12 separate calls cost more than the work itself.
function Get-WigleFields($map) {
    $f = @{}
    foreach ($k in $ALIAS_KEYS) {
        $names = $ALIAS[$k]
        $val = $null
        foreach ($n in $names) {
            if ($map.ContainsKey($n)) {
                $v = $map[$n]
                if ($null -ne $v -and "$v" -ne '') { $val = $v; break }
            }
        }
        $f[$k] = $val
    }
    return $f
}

function Format-WigleTime($v) {
    if ($null -eq $v) { return '' }
    if ($v -is [long] -or $v -is [int] -or $v -is [double] -or $v -is [decimal]) {
        # epoch seconds or milliseconds
        $n = [double]$v
        if ($n -gt 1e12) { $n = $n / 1000 }
        try { return ([DateTimeOffset]::FromUnixTimeSeconds([long]$n)).UtcDateTime.ToString('yyyy-MM-dd HH:mm:ss') } catch { return "$v" }
    }
    $s = "$v"
    # normalise without parsing: cut timezone / fraction, T -> space
    if ($s.Length -ge 19 -and $s[4] -eq '-' -and $s[7] -eq '-') { return $s.Substring(0, 19).Replace([char]84, [char]32) }
    if ($s.Length -ge 10 -and $s[4] -eq '-' -and $s[7] -eq '-') { return $s.Substring(0, 10) + ' 00:00:00' }
    return $s
}

# One call per row for the whole CSV line. The escaping is inlined here on
# purpose: calling ConvertTo-WigleCsvField per column made this the second
# biggest cost.
function Build-WigleRow($f) {
    $sb = New-Object System.Text.StringBuilder(160)
    $first = $true
    foreach ($k in $ROW_KEYS) {
        if (-not $first) { [void]$sb.Append(',') }
        $first = $false
        if ($k -eq 'Empty') { continue }                                  # RCOIs + MfgrId stay empty
        if ($k -eq 'LatRaw') { [void]$sb.Append($f['Lat'].ToString($script:InvCulture)); continue }
        if ($k -eq 'LonRaw') { [void]$sb.Append($f['Lon'].ToString($script:InvCulture)); continue }
        $v = $f[$k]
        if ($null -eq $v) { continue }
        if ($v -is [string]) {
            if ($v.Length -eq 0) { continue }
            if ($v.IndexOfAny($CSV_SPECIAL) -ge 0) { [void]$sb.Append('"').Append($v.Replace('"', '""')).Append('"') }
            else { [void]$sb.Append($v) }
            continue
        }
        if ($v -is [bool]) { [void]$sb.Append($(if ($v) { 'true' } else { 'false' })); continue }
        if ($v -is [System.Array]) { $s = ($v | ForEach-Object { "$_" }) -join ';' }
        elseif ($v -is [System.Management.Automation.PSCustomObject]) {
            $s = ($v.PSObject.Properties | ForEach-Object { "$($_.Value)" }) -join ';'
        }
        else { $s = "$v" }
        if ($s.Length -eq 0) { continue }
        if ($s.IndexOfAny($CSV_SPECIAL) -ge 0) { [void]$sb.Append('"').Append($s.Replace('"', '""')).Append('"') }
        else { [void]$sb.Append($s) }
    }
    return $sb.ToString()
}

# ------------------------------------------------- field aliases (input)
# Order = priority. Extend if your source uses different names.
$ALIAS = @{
    Mac = @('mac', 'bssid', 'macAddress', 'mac_address', 'addr', 'address', 'stationMac', 'clientMac')
    Ssid = @('ssid', 'networkName', 'network', 'essid', 'beaconSsid', 'name')
    Auth = @('auth', 'authMode', 'auth_mode', 'security', 'encryption', 'enc', 'capability')
    Seen = @('ts', 'time', 'timestamp', 'firstSeen', 'first_seen', 'seen', 'date', 'datetime', 'observed', 'capturedAt')
    Chan = @('channel', 'chan', 'ch')
    Freq = @('frequency', 'freq', 'mhz')
    Rssi = @('rssi', 'signal', 'signalDbm', 'dbm', 'level', 'power', 'sig')
    Lat = @('lat', 'latitude', 'currentLatitude', 'gpsLat', 'gps_lat', 'y')
    Lon = @('lon', 'lng', 'longitude', 'currentLongitude', 'gpsLon', 'gps_lon', 'long', 'x')
    Alt = @('alt', 'altitude', 'altitudeMeters', 'height', 'elev')
    Acc = @('accuracy', 'accuracyMeters', 'acc', 'precision')
    Type = @('type', 'radio', 'radioType', 'band')
}

# Pre-computed lookups: the per-row function calls were the bottleneck.
$ALIAS_KEYS = [string[]]@($ALIAS.Keys)
$ROW_KEYS = [string[]]@('Mac', 'Ssid', 'Auth', 'Seen', 'Chan', 'Freq', 'Rssi', 'LatRaw', 'LonRaw', 'Alt', 'Acc', 'Empty', 'Empty', 'Type')
$script:InvCulture = [Globalization.CultureInfo]::InvariantCulture
$CSV_SPECIAL = [char[]]@([char]34, [char]44, [char]13, [char]10)

$HEADER = 'MAC,SSID,AuthMode,FirstSeen,Channel,Frequency,RSSI,CurrentLatitude,CurrentLongitude,AltitudeMeters,AccuracyMeters,RCOIs,MfgrId,Type'
$PRE = 'WigleWifi-1.6,appRelease=jsonl-convert,model=convert,release=1.0,device=local,display=local,board=local,brand=local,star=Sol,body=4,subBody=0'

# ---------------------------------------------------------------- reading

if (-not (Test-Path -LiteralPath $InputFile)) { throw "File not found: $InputFile" }
$InputFile = (Resolve-Path -LiteralPath $InputFile).Path
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Split-Path -Parent $InputFile }
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Force -Path $OutDir | Out-Null }

$baseName = [IO.Path]::GetFileNameWithoutExtension($InputFile)
if ($baseName -match '\.jsonl$|\.ndjson$|\.json$') { $baseName = $baseName.Substring(0, $baseName.LastIndexOf('.')) }   # scan.jsonl.gz -> scan
$bytesPerMb = 1024 * 1024
$maxBytes = [Math]::Max(1, $MaxMB) * $bytesPerMb
$enc = New-Object Text.UTF8Encoding($true)
$crlf = [char]13 + [char]10

$reader = $null
try {
    if ($InputFile -match '\.gz$') {
        $fs = [IO.File]::OpenRead($InputFile)
        $gz = New-Object IO.Compression.GZipStream($fs, [IO.Compression.CompressionMode]::Decompress)
        $reader = New-Object IO.StreamReader($gz, [Text.Encoding]::UTF8)
    } else {
        $reader = New-Object IO.StreamReader([IO.File]::OpenRead($InputFile), [Text.Encoding]::UTF8)
    }

    $partNo = 0
    $writer = $null
    $outPath = $null
    $partBytes = 0
    $partRows = 0
    $totalRows = 0
    $noGps = 0
    $noMac = 0
    $badJson = 0
    $created = New-Object System.Collections.Generic.List[object]
    $stopwatch = [Diagnostics.Stopwatch]::StartNew()

    $invariant = [Globalization.CultureInfo]::InvariantCulture
    $headerBytes = [Text.Encoding]::UTF8.GetByteCount($PRE) + [Text.Encoding]::UTF8.GetByteCount($HEADER) + 4

    while (($line = $reader.ReadLine()) -ne $null) {
        if ($line.Length -eq 0) { continue }
        $totalRows++

        try { $obj = ConvertFrom-Json -InputObject $line -ErrorAction Stop }
        catch { $badJson++; continue }

        $map = @{}
        foreach ($p in $obj.PSObject.Properties) {
            if ($null -ne $p.Value) { $map[$p.Name] = $p.Value }
        }

        $f = Get-WigleFields $map

        # position is mandatory for WDGWars
        $latD = $null; $lonD = $null
        $raw = $f['Lat']
        if ($null -ne $raw) { try { $latD = [double]::Parse("$raw", $invariant) } catch { try { $latD = [double]$raw } catch { } } }
        $raw = $f['Lon']
        if ($null -ne $raw) { try { $lonD = [double]::Parse("$raw", $invariant) } catch { try { $lonD = [double]$raw } catch { } } }
        if ($null -eq $latD -or $null -eq $lonD -or $latD -lt -90 -or $latD -gt 90 -or $lonD -lt -180 -or $lonD -gt 180) {
            $noGps++; continue
        }
        $f['Lat'] = $latD
        $f['Lon'] = $lonD

        $mac = $f['Mac']
        if ($null -eq $mac -or "$mac" -eq '') { $noMac++; continue }

        $f['Seen'] = Format-WigleTime $f['Seen']

        $chan = $f['Chan']
        $freq = $f['Freq']
        # frequency is often missing: derive it from the channel
        if (($null -eq $freq -or "$freq" -eq '') -and $null -ne $chan) {
            $c = 0; try { $c = [int]$chan } catch { }
            if ($c -ge 1 -and $c -le 14) { $freq = 2407 + ($c * 5) }
            elseif ($c -ge 32 -and $c -le 177) { $freq = 5000 + ($c * 5) }
            $f['Freq'] = $freq
        }
        # RSSI as a whole number
        $rssi = $f['Rssi']
        if ($null -ne $rssi) { try { $f['Rssi'] = [int][Math]::Round([double]$rssi) } catch { } }
        # channel from frequency, if only the frequency is present
        if (($null -eq $chan -or "$chan" -eq '') -and $null -ne $freq) {
            $fv = 0; try { $fv = [int]$freq } catch { }
            if ($fv -ge 2412 -and $fv -le 2484) { $f['Chan'] = if ($fv -eq 2484) { 14 } else { [int](($fv - 2407) / 5) } }
            elseif ($fv -ge 5000 -and $fv -le 5895) { $f['Chan'] = [int](($fv - 5000) / 5) }
        }

        $row = Build-WigleRow $f
        $rowBytes = [Text.Encoding]::UTF8.GetByteCount($row) + 2

        # open a new part?
        if ($null -eq $writer -or ($partBytes + $rowBytes) -gt $maxBytes -or $partRows -ge $MaxRows) {
            if ($null -ne $writer) { $writer.Flush(); $writer.Dispose(); $created.Add([PSCustomObject]@{ Path = $outPath; Bytes = $partBytes; Rows = $partRows }) }
            $partNo++
            $outPath = Join-Path $OutDir ("{0}-p{1}.csv" -f $baseName, $partNo)
            $fs2 = [IO.File]::Create($outPath)
            $writer = New-Object IO.StreamWriter($fs2, $enc)
            $writer.NewLine = $crlf
            $writer.WriteLine($PRE)
            $writer.WriteLine($HEADER)
            $partBytes = $headerBytes
            $partRows = 0
        }

        $writer.WriteLine($row)
        $partBytes += $rowBytes
        $partRows++

        if (($totalRows % 100000) -eq 0) {
            Write-Host ("  ... {0:N0} rows read, {1} part(s) so far" -f $totalRows, $partNo)
        }
    }

    if ($null -ne $writer) { $writer.Flush(); $writer.Dispose(); $created.Add([PSCustomObject]@{ Path = $outPath; Bytes = $partBytes; Rows = $partRows }) }
}
finally {
    if ($null -ne $reader) { $reader.Close() }
}

# ---------------------------------------------------------------- result

$stopwatch.Stop()
$noGpsShown = $false
Write-Host ''
Write-Host '========================================================='
Write-Host ('  Input     : ' + $InputFile)
Write-Host ('  Format    : Wigle 1.6 (MAC,SSID,AuthMode,FirstSeen,...)')
Write-Host ('  Read      : {0:N0} rows in {1:N1} s ({2:N0} rows/s)' -f $totalRows, $stopwatch.Elapsed.TotalSeconds, $(if ($stopwatch.Elapsed.TotalSeconds -gt 0) { $totalRows / $stopwatch.Elapsed.TotalSeconds } else { 0 }))
Write-Host ('  Written   : {0} CSV file(s), max {1} MB / {2:N0} rows per part' -f $created.Count, $MaxMB, $MaxRows)
if ($noGps -gt 0) { Write-Host ('  NO GPS    : {0:N0} rows skipped (WDGWars needs a position)' -f $noGps) -ForegroundColor Yellow; $noGpsShown = $true }
if ($noMac -gt 0) { Write-Host ('  NO MAC    : {0:N0} rows skipped' -f $noMac) -ForegroundColor Yellow; $noGpsShown = $true }
if ($badJson -gt 0) { Write-Host ('  BROKEN    : {0:N0} lines were not valid JSON' -f $badJson) -ForegroundColor Red; $noGpsShown = $true }
Write-Host '---------------------------------------------------------'
foreach ($c in $created) {
    Write-Host ('  {0}  ({1:N1} MB, {2:N0} rows)' -f (Split-Path $c.Path -Leaf), ($c.Bytes / $bytesPerMb), $c.Rows)
}
Write-Host '========================================================='
Write-Host ''
Write-Host '  Next step: upload the CSV file(s) at WDGWars via'
Write-Host '  drag & drop (.csv is accepted there).'
Write-Host ''

# machine readable result for further processing
$created | ConvertTo-Json -Depth 3 | Write-Output
