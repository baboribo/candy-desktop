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
    while ([DateTime]::UtcNow -lt $deadline) {
        $app.Refresh()
        if ($app.HasExited) { throw "Candy exited unexpectedly ($($app.ExitCode))." }
        if (Test-Path $shelf) {
            $state = Get-Content -LiteralPath $shelf -Raw -Encoding utf8 | ConvertFrom-Json
            if ($state.Current.TrackFile -and $state.History.Count -gt 0 -and $state.Position -gt 0.1) {
                Write-Output "Candy played $($state.Current.Title) to $($state.Position) seconds."
                return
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
    throw 'The packaged desktop player did not persist an advancing local track.'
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
