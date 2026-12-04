[CmdletBinding()]
param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot "dist"),
    [string] $Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$stage = Join-Path ([IO.Path]::GetTempPath()) ("Candy-" + [Guid]::NewGuid())
$publish = Join-Path $stage "Candy"
$archive = Join-Path $stage "Candy-win-x64.zip"
$target = [IO.Path]::GetFullPath($OutputDirectory)
$common = @("-c", $Configuration, "-r", "win-x64", "--self-contained", "true", "-p:DebugType=None", "-p:DebugSymbols=false")

function Publish-CandyProject([string] $Project, [string] $Destination) {
    & dotnet publish (Join-Path $PSScriptRoot $Project) @common -o $Destination
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $Project (exit $LASTEXITCODE)"
    }
}

try {
    New-Item -ItemType Directory -Path $publish -Force | Out-Null
    Publish-CandyProject "Candy.Desktop/Candy.Desktop.csproj" $publish
    Publish-CandyProject "Candy.Web/Candy.Web.csproj" (Join-Path $publish "web")
    foreach ($name in @("README.md", "THIRD-PARTY-NOTICES.md")) {
        $file = Join-Path $PSScriptRoot $name
        if (Test-Path $file) { Copy-Item $file $publish }
    }
    $docs = New-Item -ItemType Directory -Path (Join-Path $publish "docs") -Force
    Copy-Item (Join-Path $PSScriptRoot "docs/song-select.webp") $docs.FullName
    Copy-Item (Join-Path $PSScriptRoot "docs/lazer-design.md") $docs.FullName
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($publish, $archive, [IO.Compression.CompressionLevel]::Optimal, $true)
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Move-Item -Force $archive (Join-Path $target "Candy-win-x64.zip")
    Write-Output (Join-Path $target "Candy-win-x64.zip")
}
finally {
    if (Test-Path $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
