param([string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'build.ps1') -Configuration $Configuration -BuildOnly
$manifest = Get-Content -LiteralPath (Join-Path $root 'manifest.json') -Raw | ConvertFrom-Json
if (-not (Test-Path (Join-Path $root 'icon.png'))) { throw 'Missing icon.png' }
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$path = Join-Path $dist "BouncyCastle-$($manifest.version_number).zip"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stream = [IO.File]::Open($path, [IO.FileMode]::Create)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in @('manifest.json','icon.png','README.md','CHANGELOG.md','LICENSE')) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $root $file),$file) | Out-Null
        }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $root "bin\$Configuration\BouncyCastle.dll"),'BepInEx/plugins/BouncyCastle/BouncyCastle.dll') | Out-Null
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
Write-Host "Package written to $path"

