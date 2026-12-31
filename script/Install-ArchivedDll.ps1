<#
.SYNOPSIS
  Reinstall an archived ChaoticCEO build into ModsLocal without rebuilding.

.DESCRIPTION
  Copies .dll-archive/<version>[+compile]/ChaoticCEO.Link.dll, Dependencies,
  and Brain over the live ModsLocal install and prints the SHA-256 so you can
  confirm the installed copy matches the vault. Older archives that still hold
  ChaoticCEO.dll install that single file. Use with the vault Regress-Soak
  tools after a rollback:

    python .dll-archive/tools/Regress-Soak.py --expect-version <ver> --watch

.PARAMETER Version
  Public version (e.g. 1.24.3.19) or full folder name (1.24.3.19+1159).
  When only the public version is given, the highest compile folder wins.

.PARAMETER RepoRoot
  Repository root. Defaults to the parent of this script's directory.

.PARAMETER LatestGood
  Install whatever .dll-archive/latest-good.txt points at.
#>
[CmdletBinding()]
param(
    [string] $Version = "",
    [string] $RepoRoot = "",
    [switch] $LatestGood
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not $RepoRoot) {
    $RepoRoot = Split-Path -Parent (Split-Path -Parent $PSCommandPath)
}

$archiveRoot = Join-Path $RepoRoot ".dll-archive"
$modsDir = Join-Path $env:USERPROFILE "AppData\LocalLow\Hovgaard Games\Big Ambitions\ModsLocal\ChaoticCEO"
$modsDll = Join-Path $modsDir "ChaoticCEO.Link.dll"

if (-not (Test-Path -LiteralPath $archiveRoot)) {
    throw "Archive root missing: $archiveRoot. Run Archive-Dll.ps1 after a Release build."
}

$folderName = ""
if ($LatestGood) {
    $latestPath = Join-Path $archiveRoot "latest-good.txt"
    if (-not (Test-Path -LiteralPath $latestPath)) {
        throw "latest-good.txt not found. Pass -Version or archive with -MarkLatestGood after a regress PASS."
    }
    $folderName = (Get-Content -LiteralPath $latestPath -Raw).Trim()
} elseif (-not $Version) {
    throw "Pass -Version <public-version> or -LatestGood."
} elseif (Test-Path -LiteralPath (Join-Path $archiveRoot $Version)) {
    $folderName = $Version
} else {
    $matches = @(Get-ChildItem -LiteralPath $archiveRoot -Directory |
        Where-Object { $_.Name -eq $Version -or $_.Name.StartsWith("$Version+") } |
        Sort-Object Name)
    if ($matches.Count -eq 0) {
        throw "No archive folder matching version $Version under $archiveRoot"
    }
    $folderName = $matches[-1].Name
}

$srcDir = Join-Path $archiveRoot $folderName
$srcDll = Join-Path $srcDir "ChaoticCEO.Link.dll"
if (-not (Test-Path -LiteralPath $srcDll)) {
    $srcDll = Join-Path $srcDir "ChaoticCEO.dll"
    $modsDll = Join-Path $modsDir "ChaoticCEO.dll"
}
$manifestPath = Join-Path $srcDir "manifest.json"

if (-not (Test-Path -LiteralPath $srcDll)) {
    throw "Archived DLL missing: $srcDll"
}

New-Item -ItemType Directory -Force -Path $modsDir | Out-Null
Copy-Item -LiteralPath $srcDll -Destination $modsDll -Force
$coreSrc = Join-Path $srcDir "Dependencies\ChaoticCEO.Core.dll"
if (Test-Path -LiteralPath $coreSrc) {
    $coreDestDir = Join-Path $modsDir "Dependencies"
    New-Item -ItemType Directory -Force -Path $coreDestDir | Out-Null
    Copy-Item -LiteralPath $coreSrc -Destination (Join-Path $coreDestDir "ChaoticCEO.Core.dll") -Force
}
$brainSrc = Join-Path $srcDir "Brain"
if (Test-Path -LiteralPath $brainSrc) {
    $brainDest = Join-Path $modsDir "Brain"
    New-Item -ItemType Directory -Force -Path $brainDest | Out-Null
    Copy-Item -Path (Join-Path $brainSrc "*") -Destination $brainDest -Force
}

$installedHash = (Get-FileHash -LiteralPath $modsDll -Algorithm SHA256).Hash.ToLowerInvariant()
$expectedHash = ""
if (Test-Path -LiteralPath $manifestPath) {
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $expectedHash = [string] $manifest.sha256
}

if ($expectedHash -and $expectedHash -ne $installedHash) {
    throw "Installed hash $installedHash does not match manifest $expectedHash"
}

$publicVersion = $folderName.Split("+")[0]
Write-Host "dll.installed folder=$folderName path=$modsDll sha256=$installedHash expect_version=$publicVersion"
Write-Host "dll.installed Next: python .dll-archive/tools/Regress-Soak.py --expect-version $publicVersion --watch"
exit 0
