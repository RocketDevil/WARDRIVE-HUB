# Local test server for the uploader.
# Accepts an upload and puts it into data\mock\incoming\ - that way you can
# test the complete upload flow without sending data to real databases.
#
# Start:  powershell -ExecutionPolicy Bypass -File mock-server.ps1
# Target: http://127.0.0.1:8788/hub-upload

$ErrorActionPreference = 'Stop'
$port = 8788
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$incoming = Join-Path $root 'data\mock\incoming'
New-Item -ItemType Directory -Force -Path $incoming | Out-Null

$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://127.0.0.1:$port/")
$listener.Start()

Write-Host ''
Write-Host '  MOCK SERVER runs on http://127.0.0.1:'"$port"
Write-Host '  Incoming files land in:' $incoming
Write-Host '  Quit with Ctrl+C'
Write-Host ''

while ($listener.IsListening) {
    try {
        $ctx = $listener.GetContext()
    } catch {
        break
    }

    $req = $ctx.Request
    $res = $ctx.Response

    if ($req.Url.AbsolutePath -eq '/hub-upload') {
        $name = $req.Headers['X-File-Name']
        if (-not $name) { $name = 'upload.bin' }
        $name = ($name -replace '[^\w\.\-]', '_')
        $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
        $target = Join-Path $incoming "$stamp-$name"

        $ms = New-Object System.IO.MemoryStream
        $req.InputStream.CopyTo($ms)
        $bytes = $ms.ToArray()
        [System.IO.File]::WriteAllBytes($target, $bytes)

        $head = ($bytes | Select-Object -First 1)
        $lines = [System.Text.Encoding]::UTF8.GetString($bytes) -split "`n" | Select-Object -First 3
        Write-Host ("  [+] {0}  ({1} bytes) -> {2}" -f $req.Url.AbsolutePath, $bytes.Length, (Split-Path $target -Leaf))
        foreach ($l in $lines) { if ($l) { Write-Host ("      " + $l.Trim()) } }

        $out = [System.Text.Encoding]::UTF8.GetBytes('{"ok":true,"imported":0,"captured":0,"local":"mock","bytes":' + $bytes.Length + '}')
        $res.StatusCode = 200
        $res.ContentType = 'application/json'
        $res.ContentLength64 = $out.Length
        $res.OutputStream.Write($out, 0, $out.Length)
    }
    else {
        $out = [System.Text.Encoding]::UTF8.GetBytes('{"ok":true,"mock":true}')
        $res.StatusCode = 200
        $res.ContentType = 'application/json'
        $res.ContentLength64 = $out.Length
        $res.OutputStream.Write($out, 0, $out.Length)
    }
    $res.OutputStream.Close()
}

$listener.Stop()
