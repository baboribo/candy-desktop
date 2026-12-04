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
    $pattern = '\Asurface=(Music|Account|Consent|Blank|Other);navigation=(Pending|DomReady|Complete|Failed);http=(0|[1-5][0-9]{2});bridge=(Ready|Absent);controller=(True|False);media=(None|Empty|Metadata|Current|Future|Enough);playerState=(-2|-1|0|1|2|3|5);mediaError=[0-4];serviceError=(True|False);playability=(Unknown|OK|LoginRequired|AgeCheckRequired|Unplayable|Error|Other)\z'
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
            if ($message.type -eq 'playback-error' -and $message.message -ceq '이 곡은 Candy 안의 재생 화면에서 한 번 눌러 시작해 주세요.') {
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

function Test-PublicPlayback([IntPtr] $ParentWindow) {
    $name = 'CandyMusic-' + [Guid]::NewGuid().ToString('N')
    $pipe = [IO.Pipes.NamedPipeServerStream]::new($name, 'InOut', 1, 'Byte', 'Asynchronous, CurrentUserOnly')
    $helper = Start-Process (Join-Path $player 'web/Candy.Web.exe') -ArgumentList $name,($ParentWindow.ToInt64().ToString([Globalization.CultureInfo]::InvariantCulture)) -PassThru
    try {
        $limit = [TimeSpan]::FromSeconds(60)
        $null = $pipe.WaitForConnectionAsync().WaitAsync($limit).GetAwaiter().GetResult()
        $reader = [IO.StreamReader]::new($pipe)
        $greeting = $reader.ReadLineAsync().WaitAsync($limit).GetAwaiter().GetResult() | ConvertFrom-Json
        if ($greeting.type -ne 'ready') { throw "WebView2 did not initialise. $($greeting.message)" }
        $embedded = [CandyWindowProbe]::FindChild($ParentWindow, $helper.Id)
        if ($embedded -eq 0 -or [CandyWindowProbe]::HasVisibleTopLevel($helper.Id) -or [CandyWindowProbe]::IsWindowVisible($embedded)) {
            throw 'Background playback created a separate window or failed to attach inside the desktop client.'
        }
        Write-Output 'The packaged playback engine is a hidden child of the actual Candy desktop window.'
        $writer = [IO.StreamWriter]::new($pipe, [Text.UTF8Encoding]::new($false), 1024, $true)
        $writer.AutoFlush = $true
        $writer.WriteLine('{"action":"viewport","viewport":{"x":18,"y":160,"width":320,"height":210,"visible":true,"mediaOnly":true}}')
        $deadline = [DateTime]::UtcNow.AddSeconds(8)
        while ([DateTime]::UtcNow -lt $deadline -and (-not [CandyWindowProbe]::IsWindowVisible($embedded) -or
               -not [CandyWindowProbe]::MatchesBounds($ParentWindow, $embedded, 18, 160, 320, 210))) { Start-Sleep -Milliseconds 100 }
        if (-not [CandyWindowProbe]::IsWindowVisible($embedded) -or -not [CandyWindowProbe]::MatchesBounds($ParentWindow, $embedded, 18, 160, 320, 210)) {
            throw 'The packaged player did not show the requested media viewport under the actual Candy window.'
        }
        $liveResult = Measure-PublicPlayback $reader $writer
        Write-Output $liveResult
        if (-not [CandyWindowProbe]::IsWindowVisible($embedded) -or -not [CandyWindowProbe]::MatchesBounds($ParentWindow, $embedded, 18, 160, 320, 210) -or
            [CandyWindowProbe]::HasVisibleTopLevel($helper.Id)) {
            throw 'The public track left the requested inline media viewport or opened a separate window.'
        }
        if ($env:GITHUB_STEP_SUMMARY) { Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $liveResult }
    }
    finally {
        $pipe.Dispose()
        if (-not $helper.WaitForExit(5000)) { $helper.Kill($true) }
        $helper.Dispose()
    }
}

function Save-SearchSnapshot([IntPtr] $Window, [string] $Name) {
    try {
        Add-Type -AssemblyName System.Drawing.Common
        $size = [CandyWindowProbe]::ClientSize($Window)
        $directory = Join-Path $env:RUNNER_TEMP 'Candy-search-test'
        [void][IO.Directory]::CreateDirectory($directory)
        $bitmap = [Drawing.Bitmap]::new($size[0], $size[1])
        try {
            $graphics = [Drawing.Graphics]::FromImage($bitmap)
            try {
                $dc = $graphics.GetHdc()
                try { $ok = [CandyWindowProbe]::PrintWindow($Window, $dc, 3) }
                finally { $graphics.ReleaseHdc($dc) }
            }
            finally { $graphics.Dispose() }
            if ($ok) { $bitmap.Save((Join-Path $directory "$Name.png"), [Drawing.Imaging.ImageFormat]::Png) }
        }
        finally { $bitmap.Dispose() }
    } catch { Write-Warning 'The test window screenshot was unavailable.' }
}

function Test-NativeOnlineSearch([Diagnostics.Process] $App, [string] $ShelfPath) {
    $window = $App.MainWindowHandle
    # Use the shipped osu! text box, paste command, submit action and selected result.
    # A watch URL produces one local search result even when the hosted VM cannot stream YouTube.
    $trackId = 'RgOQ-ArGc9s'
    $url = "https://music.youtube.com/watch?v=$trackId"
    $inputDeadline = [DateTime]::UtcNow.AddSeconds(30)
    $confirmedInput = $false
    while ([DateTime]::UtcNow -lt $inputDeadline -and -not $confirmedInput) {
        [CandyWindowProbe]::PressShortcut($window, 75) # Open/focus search.
        Start-Sleep -Milliseconds 500
        Set-Clipboard -Value $url
        [CandyWindowProbe]::PressShortcut($window, 65)
        [CandyWindowProbe]::PressShortcut($window, 86)
        Start-Sleep -Milliseconds 500
        # Round-trip the real field through Candy's Copy action. A clipboard sentinel
        # distinguishes a successful copy from the value the test supplied for Paste.
        Set-Clipboard -Value 'Candy search verification'
        [CandyWindowProbe]::PressShortcut($window, 65)
        [CandyWindowProbe]::PressShortcut($window, 67)
        $copyDeadline = [DateTime]::UtcNow.AddSeconds(2)
        while ([DateTime]::UtcNow -lt $copyDeadline) {
            if ((Get-Clipboard -Raw).TrimEnd() -ceq $url) { $confirmedInput = $true; break }
            Start-Sleep -Milliseconds 100
        }
    }
    if (-not $confirmedInput) {
        Save-SearchSnapshot $window 'search-input'
        throw 'The shipped native search text box did not round-trip the test URL via paste and copy.'
    }
    Write-Output 'The native SDL search text box round-tripped the exact test URL via the Windows clipboard.'
    [CandyWindowProbe]::PressKeys($window, 13) # Submit the verified query.
    $lastActivate = [DateTime]::UtcNow
    $deadline = [DateTime]::UtcNow.AddSeconds(35)
    $selection = $false
    $sawInlineDock = $false
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($App.HasExited) { throw 'Candy exited while selecting an online search result.' }
        $state = Get-Content -LiteralPath $ShelfPath -Raw -Encoding utf8 | ConvertFrom-Json
        $selection = $state.Current.Id -ceq $trackId
        if (-not $selection -and ([DateTime]::UtcNow - $lastActivate).TotalSeconds -ge 1.5) {
            [CandyWindowProbe]::PressKeys($window, 13) # Activate the selected result once the osu! drawables have loaded.
            $lastActivate = [DateTime]::UtcNow
        }
        foreach ($engine in @(Get-Process -Name 'Candy.Web' -ErrorAction SilentlyContinue)) {
            if ([CandyWindowProbe]::HasVisibleTopLevel($engine.Id)) { throw 'Selecting a search result opened a separate window.' }
            $child = [CandyWindowProbe]::FindChild($window, $engine.Id)
            if ([CandyWindowProbe]::IsVisibleMediaDock($window, $child)) { $sawInlineDock = $true }
            if ($selection -and $sawInlineDock) {
                Write-Output 'Native search selected its YouTube Music result, and the packaged player displayed the media dock inside Candy.'
                return
            }
        }
        Start-Sleep -Milliseconds 80
    }
    Save-SearchSnapshot $window 'search-result'
    throw "The packaged native search did not display its selected track in the player. Selection persisted=$selection, inline dock=$sawInlineDock."
}

function Test-AccountSurface([Diagnostics.Process] $App) {
    $window = $App.MainWindowHandle
    [CandyWindowProbe]::PressKeys($window, 17, 16, 65) # Ctrl+Shift+A opens the native account page.
    Start-Sleep -Milliseconds 750
    [CandyWindowProbe]::PressKeys($window, 13) # Activate the account sign-in action.
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    $surface = [IntPtr]::Zero
    $engineId = 0
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($App.HasExited) { throw 'Candy exited while opening account sign-in.' }
        foreach ($engine in @(Get-Process -Name 'Candy.Web' -ErrorAction SilentlyContinue)) {
            $child = [CandyWindowProbe]::FindChild($window, $engine.Id)
            if ([CandyWindowProbe]::HasVisibleTopLevel($engine.Id)) { throw 'Account sign-in opened a separate top-level window.' }
            if ($child -ne 0 -and [CandyWindowProbe]::IsWindowVisible($child)) {
                $surface = $child
                $engineId = $engine.Id
                break
            }
        }
        if ($surface -ne 0) { break }
        Start-Sleep -Milliseconds 200
    }
    if ($surface -eq 0) { throw 'The native account action did not show sign-in inside the Candy window.' }
    [CandyWindowProbe]::PressKeys($window, 17, 16, 65)
    $deadline = [DateTime]::UtcNow.AddSeconds(8)
    while ([CandyWindowProbe]::IsWindowVisible($surface) -and [DateTime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 100 }
    if ([CandyWindowProbe]::IsWindowVisible($surface) -or [CandyWindowProbe]::HasVisibleTopLevel($engineId)) {
        throw 'The embedded account surface was still visible after returning to the native player.'
    }
    Write-Output 'The packaged Candy account page opened sign-in inside its SDL window, and returned to the native player.'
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
Add-Type -Path (Join-Path $PSScriptRoot 'web-fixture/WindowProbe.cs')
$shelf = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Candy/library.json'
$app = Start-Process (Join-Path $player 'Candy.exe') -PassThru
$desktopFailure = $null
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
            [CandyWindowProbe]::PressKeys($window, 32)
            $lastInput = [DateTime]::UtcNow
        }
        Start-Sleep -Milliseconds 300
    }
    if (-not $played) { throw 'The packaged desktop player did not persist an advancing local track.' }
    Test-PublicPlayback $app.MainWindowHandle
    Test-AccountSurface $app
    Test-NativeOnlineSearch $app $shelf
}
catch {
    $desktopFailure = $_
    Write-Warning $desktopFailure.Exception.Message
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

if ($desktopFailure) { throw $desktopFailure }
