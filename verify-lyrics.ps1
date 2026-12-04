# Read-only live check of the registered Candy reference song. Run from the source checkout.
[CmdletBinding()]
param(
    [string]$VideoId = 'RgOQ-ArGc9s',
    [string]$Config = (Join-Path $PSScriptRoot 'Candy.Desktop/candy-server.json')
)
$ErrorActionPreference = 'Stop'
if ($VideoId -notmatch '^[a-zA-Z0-9_-]{11}$') { throw 'Provide an 11-character YouTube video ID.' }
$server = Get-Content -LiteralPath $Config -Raw -Encoding UTF8 | ConvertFrom-Json
$key = $env:CANDY_SUPABASE_PUBLISHABLE_KEY
if ([string]::IsNullOrWhiteSpace($key)) { $key = $server.publishableKey }
if ([string]::IsNullOrWhiteSpace($key)) { throw 'Set a public key in candy-server.json or CANDY_SUPABASE_PUBLISHABLE_KEY.' }
$url = [Uri]::new([Uri]$server.url, '/functions/v1/lyrics-song')
if ($url.Scheme -ne 'https') { throw 'Candy server URL must use HTTPS.' }
$doc = Invoke-RestMethod -Method Post -Uri $url -Headers @{ apikey = $key } -ContentType 'application/json' -Body (@{ video_id = $VideoId } | ConvertTo-Json) -TimeoutSec 20
if ($doc.doc.format -ne 3 -or $null -eq $doc.number -or $doc.doc.lines.Count -lt 1) { throw 'Expected a non-empty Candy format 3 revision.' }
$timed = @($doc.doc.lines | Where-Object { $null -ne $_.start -and $null -ne $_.end })
foreach ($line in $timed) {
    if ($line.start -lt 0 -or $line.end -lt $line.start) { throw 'A timed line contains invalid bounds.' }
}
if ($VideoId -eq 'RgOQ-ArGc9s' -and ($doc.main_video_id -ne $VideoId -or $timed.Count -lt 1)) {
    throw 'The reference song no longer has the expected timing metadata.'
}
[PSCustomObject]@{
    VideoId = $VideoId
    Revision = $doc.number
    Format = $doc.doc.format
    Lines = $doc.doc.lines.Count
    TimedLines = $timed.Count
    TranslatedLines = @($doc.doc.lines | Where-Object { -not [string]::IsNullOrWhiteSpace($_.tr) }).Count
}
