# Build and install only in the local Taxman Dev profile.
param([string]$Configuration = "Release", [switch]$BuildOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$profileDir = Join-Path $env:APPDATA 'r2modmanPlus-local\REPO\profiles\Taxman Dev'
$core = Join-Path $profileDir 'BepInEx\core'
$cache = Join-Path $env:USERPROFILE '.nuget\packages'
$restore = @()
if (Test-Path (Join-Path $cache 'krafs.publicizer\2.3.0')) { $restore = @("--source", $cache) }
dotnet build @restore (Join-Path $root 'BouncyCastle.csproj') -c $Configuration "-p:BepInExCoreDir=$core"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
if ($BuildOnly) { return }

$mods = Join-Path $profileDir 'mods.yml'
$backup = "$mods.bak-castle"
$target = Join-Path $profileDir 'BepInEx\plugins\Sokenzane-BouncyCastle'
$manifest = Get-Content -LiteralPath (Join-Path $root 'manifest.json') -Raw | ConvertFrom-Json
$version = [version]$manifest.version_number
$original = [IO.File]::ReadAllText($mods)
if ($original -notmatch '(?m)^- manifestVersion: 1') { throw 'Unexpected profile index format.' }
$entryPattern = '(?m)^  name: Sokenzane-BouncyCastle\s*$'
if (-not (Test-Path -LiteralPath $backup)) { Copy-Item -LiteralPath $mods -Destination $backup }
if ($original -notmatch $entryPattern) {
    $timestamp = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
    $deps = ($manifest.dependencies | ForEach-Object { "    - $_" }) -join [Environment]::NewLine
    $entry = @"
- manifestVersion: 1
  name: Sokenzane-BouncyCastle
  authorName: Sokenzane
  websiteUrl: ''
  displayName: BouncyCastle
  description: >-
    $($manifest.description)
  gameVersion: '0'
  networkMode: both
  packageType: other
  installMode: managed
  installedAtTime: $timestamp
  loaders: []
  dependencies:
$deps
  incompatibilities: []
  optionalDependencies: []
  versionNumber:
    major: $($version.Major)
    minor: $($version.Minor)
    patch: $($version.Build)
  enabled: true
  onlineSource: false
  trustedPackage: false
"@
}
New-Item -ItemType Directory -Force -Path $target | Out-Null
foreach ($file in @("bin\$Configuration\BouncyCastle.dll",'manifest.json','icon.png','README.md','CHANGELOG.md')) {
    $source = Join-Path $root $file
    $dest = Join-Path $target (Split-Path -Leaf $file)
    if (Test-Path -LiteralPath $dest) {
        if ((Get-FileHash -LiteralPath $source).Hash -eq (Get-FileHash -LiteralPath $dest).Hash) { continue }
        $stage = "$dest.installing"
        [IO.File]::Copy($source, $stage, $false)
        [IO.File]::Replace($stage, $dest, [System.Management.Automation.Language.NullString]::Value)
    } else {
        Copy-Item -LiteralPath $source -Destination $dest
    }
}
if ($original -notmatch $entryPattern) {
    if ([IO.File]::ReadAllText($mods) -cne $original) { throw 'Profile changed during install.' }
    $nl = if ($original.Contains([Environment]::NewLine)) { [Environment]::NewLine } else { [char]10 }
    $prefix = if ($original.EndsWith([string][char]10)) { '' } else { $nl }
    [IO.File]::AppendAllText($mods, "$prefix" + ($entry -replace '\r?\n', $nl) + $nl, [Text.UTF8Encoding]::new($false))
}
else {
    # Restrict the replacement to the exact package entry and its version fields.
    $entries = [regex]::Matches($original, '(?ms)^- manifestVersion: [^\n]*\r?\n  name: Sokenzane-BouncyCastle\r?\n.*?(?=^- manifestVersion: |\z)')
    if ($entries.Count -ne 1) { throw 'Expected one Bouncy Castle entry.' }
    $item = $entries[0]
    $pattern = '(?m)^  versionNumber:\r?\n    major: \d+\r?\n    minor: \d+\r?\n    patch: \d+'
    if ($item.Value -notmatch $pattern) { throw 'Unexpected version fields.' }
    $block = $item.Value
    foreach ($pair in @{major=$version.Major; minor=$version.Minor; patch=$version.Build}.GetEnumerator()) {
        $label = "    $($pair.Key): "
        $block = $block -replace ("(?m)^"+$label+'\d+'), ($label+$pair.Value)
    }
    if ($block -cne $item.Value) {
        $updated = $original.Remove($item.Index,$item.Length).Insert($item.Index,$block)
        if ([IO.File]::ReadAllText($mods) -cne $original) { throw 'Profile changed during install.' }
        $bytes = [IO.File]::ReadAllBytes($mods)
        $encoding = [Text.UTF8Encoding]::new($bytes[0] -eq 239)
        $stage = "$mods.installing"
        [IO.File]::WriteAllText($stage,$updated,$encoding)
        [IO.File]::Replace($stage,$mods,[System.Management.Automation.Language.NullString]::Value)
    }
}
Write-Host "Installed Bouncy Castle $version in Taxman Dev."

