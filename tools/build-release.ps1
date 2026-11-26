param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\ReaMaster.Desktop\ReaMaster.Desktop.csproj"
$outDir = Join-Path $root "releases"

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

Write-Host "Running ReaMaster test suite..."
dotnet test (Join-Path $root "ReaMaster.sln") -c $Configuration

Write-Host "Publishing standalone ReaMaster.exe ($Runtime)..."
dotnet publish $project `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $outDir

Write-Host "Published: $(Join-Path $outDir 'ReaMaster.exe')"
