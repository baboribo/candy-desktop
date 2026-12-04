[CmdletBinding()]
param([Parameter(Mandatory)][string] $Archive)
$ErrorActionPreference = 'Stop'
$stage = Join-Path $env:RUNNER_TEMP ("CandySmoke-" + [Guid]::NewGuid())
$player = Join-Path $stage 'Candy'
[IO.Compression.ZipFile]::ExtractToDirectory($Archive, $stage)

# Verify the shipped companion completes actual WebView2 initialisation before sending any URL.
$product = 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
$registryPaths = @("HKLM:\SOFTWARE\WOW6432Node\$product", "HKCU:\SOFTWARE\$product")
if (-not ($registryPaths | Where-Object { (Get-ItemProperty $_ -ErrorAction SilentlyContinue).pv })) {
    $installer = Join-Path $stage 'MicrosoftEdgeWebview2Setup.exe'
    Invoke-WebRequest 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $installer
    $signature = Get-AuthenticodeSignature $installer
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation[, ]') {
        throw 'The WebView2 bootstrapper signature did not validate.'
    }
    $install = Start-Process $installer -ArgumentList '/silent','/install' -Wait -PassThru
    if ($install.ExitCode -ne 0) { throw "WebView2 setup exited $($install.ExitCode)." }
}

# The companion only publishes bounded diagnostic fields. Validate again at the public CI log boundary.
function Get-PublicDiagnostics([string] $Value) {
    $pattern = '\Asurface=(Music|Account|Consent|Blank|Other);navigation=(Pending|DomReady|Complete|Failed);http=(0|[1-5][0-9]{2});bridge=(Ready|Absent);controller=(True|False);media=(None|Empty|Metadata|Current|Future|Enough);playerState=(-2|-1|0|1|2|3|5);mediaError=[0-4];serviceError=(True|False)\z'
    if ($Value -cmatch $pattern) { return $Value }
}

# Public YouTube playback can require regional availability, cookies or a human gesture.
# Only fixed labels and numeric timing leave this probe. Upstream availability is advisory.
function Measure-PublicPlayback([IO.StreamReader] $Reader, [IO.StreamWriter] $Writer) {
    $videoId = 'RgOQ-ArGc9s'
    $result = 'Public YouTube Music playback not confirmed.'
    $first = $null
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    $limitSeconds = 25.0
    $sentPause = $false
    $sentPlay = $false
    $nextDiagnostic = 1
    $read = $null
    $sawState = $matched = $mediaDuration = $gesture = $false
    $diagnostic = 'diagnostic=Unavailable'
    try {
        $Writer.WriteLine((@{ action = 'open'; text = $videoId } | ConvertTo-Json -Compress))
        while ($elapsed.Elapsed.TotalSeconds -lt $limitSeconds) {
            if (-not $sentPlay -and -not $sentPause -and $elapsed.Elapsed.TotalSeconds -ge 5) {
                $Writer.WriteLine('{"action":"play"}')
                $sentPlay = $true
            }
            if ($elapsed.Elapsed.TotalSeconds -ge $nextDiagnostic) {
                $Writer.WriteLine('{"action":"diagnose"}')
                $nextDiagnostic += 7
            }
            if ($null -eq $read) { $read = $Reader.ReadLineAsync() }
            if (-not $read.Wait(200)) { continue }
            $line = $read.GetAwaiter().GetResult()
            $read = $null
            if ($null -eq $line) { break }
            $message = $line | ConvertFrom-Json
            if ($message.type -eq 'diagnostic') {
                $safe = Get-PublicDiagnostics $message.message
                if ($safe) { $diagnostic = $safe }
                continue
            }
            if ($message.type -eq 'notice' -and $message.message -ceq 'YouTube Music 창의 재생 버튼을 눌러 주세요.') {
                $gesture = $true
            }
            if ($message.type -ne 'state') { continue }
            $sawState = $true
            $state = $message.state
            if ($state.videoId -cne $videoId) { continue }
            $matched = $true
            if ($state.duration -gt 0) { $mediaDuration = $true }
            if ($state.error -or $state.ended -or $state.duration -le 0 -or $state.position -lt 0) { continue }
            if ($sentPause) {
                if (-not $state.playing) { $result += ' Pause confirmed.'; break }
            } elseif ($state.playing) {
                if ($null -eq $first) { $first = [double]$state.position; continue }
                $progress = [double]$state.position - $first
                if ($progress -lt 0.5) { continue }
                $result = 'Public YouTube Music playback progressed {0:N2} s (duration {1:N1} s).' -f $progress, $state.duration
                $Writer.WriteLine('{"action":"pause"}')
                $sentPause = $true
                $limitSeconds = [Math]::Min($limitSeconds, $elapsed.Elapsed.TotalSeconds + 4)
            }
        }
    } catch {
        # Timeouts, missing service data and a closed pipe retain the last confirmed result.
    }
    if (-not $sentPause) {
        $result += " State received=$sawState, ID matched=$matched, positive duration=$mediaDuration, gesture requested=$gesture. $diagnostic"
    }
    return $result
}

$name = 'CandyMusic-' + [Guid]::NewGuid().ToString('N')
$pipe = [IO.Pipes.NamedPipeServerStream]::new($name, 'InOut', 1, 'Byte', 'Asynchronous, CurrentUserOnly')
$helper = Start-Process (Join-Path $player 'web/Candy.Web.exe') -ArgumentList $name -PassThru
try {
    $limit = [TimeSpan]::FromSeconds(60)
    $null = $pipe.WaitForConnectionAsync().WaitAsync($limit).GetAwaiter().GetResult()
    $reader = [IO.StreamReader]::new($pipe)
    $greeting = $reader.ReadLineAsync().WaitAsync($limit).GetAwaiter().GetResult() | ConvertFrom-Json
    if ($greeting.type -ne 'ready') { throw "WebView2 did not initialise. $($greeting.message)" }
    Write-Output 'The packaged companion created a WebView2 controller.'
    $writer = [IO.StreamWriter]::new($pipe, [Text.UTF8Encoding]::new($false), 1024, $true)
    $writer.AutoFlush = $true
    $liveResult = Measure-PublicPlayback $reader $writer
    Write-Output $liveResult
    if ($env:GITHUB_STEP_SUMMARY) { Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $liveResult }
}
finally {
    $pipe.Dispose()
    if (-not $helper.WaitForExit(5000)) { $helper.Kill($true) }
    $helper.Dispose()
}

# The hosted VM has no dedicated GPU. Use Mesa on this unpacked test copy only.
$mesa = Join-Path $stage 'mesa.7z'
Invoke-WebRequest 'https://github.com/pal1000/mesa-dist-win/releases/download/26.3.1/mesa3d-26.3.1-release-msvc.7z' -OutFile $mesa
if ((Get-FileHash $mesa).Hash -ne '64e84cf13d67dd354640bf443ed0445e6a83afd06a5729f0750b3744d633b3f1') { throw 'Mesa checksum mismatch.' }
& 7z e $mesa "-o$player" x64/opengl32.dll x64/libgallium_wgl.dll -y | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not extract the software OpenGL driver.' }
$env:GALLIUM_DRIVER = 'llvmpipe'
$env:SDL_OPENGL_LIBRARY = Join-Path $player 'opengl32.dll'
$env:OSU_GRAPHICS_RENDERER = 'gl'
$env:OSU_GRAPHICS_SURFACE = 'OpenGL'
# Deliver the normal Space shortcut through the window message queue on the unattended desktop.
$env:SDL_WINDOWS_RAW_KEYBOARD = '0'
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class CandySmokeInput {
    [DllImport("user32.dll", SetLastError=true)]
    public static extern bool PostMessageW(IntPtr window, uint message, UIntPtr key, IntPtr flags);
}
'@
$shelf = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Candy/library.json'
$app = Start-Process (Join-Path $player 'Candy.exe') -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    $lastInput = [DateTime]::MinValue
    $played = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        $app.Refresh()
        if ($app.HasExited) { throw "Candy exited unexpectedly ($($app.ExitCode))." }
        if (Test-Path $shelf) {
            $state = Get-Content -LiteralPath $shelf -Raw -Encoding utf8 | ConvertFrom-Json
            if ($state.Current.TrackFile -and $state.History.Count -gt 0 -and $state.Position -gt 0.1) {
                Write-Output "Candy played $($state.Current.Title) to $($state.Position) seconds."
                $played = $true
                break
            }
        }
        if ($app.MainWindowHandle -ne 0 -and ([DateTime]::UtcNow - $lastInput).TotalSeconds -ge 4) {
            $window = $app.MainWindowHandle
            if (-not [CandySmokeInput]::PostMessageW($window, 0x0100, 32, 0x00390001)) { throw 'Could not send Space to Candy.' }
            Start-Sleep -Milliseconds 100
            $null = [CandySmokeInput]::PostMessageW($window, 0x0101, 32, -1070006271)
            $lastInput = [DateTime]::UtcNow
        }
        Start-Sleep -Milliseconds 300
    }
    if (-not $played) { throw 'The packaged desktop player did not persist an advancing local track.' }
}
finally {
    if (-not $app.HasExited) {
        $null = $app.CloseMainWindow()
        if (-not $app.WaitForExit(5000)) { $app.Kill($true) }
    }
    $app.Dispose()
    $logDir = Join-Path (Split-Path $shelf) 'logs'
    $log = Get-ChildItem $logDir -Filter '*.runtime.log' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($log) { Get-Content $log.FullName -Tail 12 }
}

# This separate fixture serves generated media from memory. It runs the published companion
# and verifies the production pipe and WebView2 bridge independently of upstream availability.
$fixture = Join-Path $stage 'fixture'
$fixtureProject = Join-Path $PSScriptRoot 'web-fixture/Candy.Fixture.csproj'
$companion = Join-Path $player 'web'
& dotnet publish $fixtureProject -c Release -r win-x64 --self-contained false "-p:CompanionDirectory=$companion" -o $fixture
if ($LASTEXITCODE -ne 0) { throw 'Could not build the WebView2 fixture host.' }
& (Join-Path $fixture 'Candy.Fixture.exe')
if ($LASTEXITCODE -ne 0) { throw 'The packaged WebView2 media bridge failed its controlled playback test.' }
