<#
.SYNOPSIS
  Archive the installed ChaoticCEO.Link.dll and snapshot soak judge tools.

.DESCRIPTION
  Copies ModsLocal ChaoticCEO.Link.dll, Dependencies, and Brain into
  .dll-archive/<version>+<compile>/ with a manifest.json (version, sha256,
  builtAt, gitSha). Also refreshes .dll-archive/tools/ with the current soak
  scripts so a git checkout rollback can still run Regress-Soak against an
  archived build.

.PARAMETER RepoRoot
  Repository root. Defaults to the parent of this script's directory.

.PARAMETER Version
  Public version folder name. Defaults to the Version/PublicVersion from the csproj.

.PARAMETER MarkLatestGood
  When set, writes .dll-archive/latest-good.txt to this archive folder name.
#>
[CmdletBinding()]
param(
    [string] $RepoRoot = "",
    [string] $Version = "",
    [switch] $MarkLatestGood
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

if (-not $RepoRoot) {
    $RepoRoot = Split-Path -Parent (Split-Path -Parent $PSCommandPath)
}

$csproj = Join-Path $RepoRoot "src\ChaoticCEO\ChaoticCEO.csproj"
$archiveRoot = Join-Path $RepoRoot ".dll-archive"
$toolsDir = Join-Path $archiveRoot "tools"
$modsRoot = Join-Path $env:USERPROFILE "AppData\LocalLow\Hovgaard Games\Big Ambitions\ModsLocal\ChaoticCEO"
$modsLocal = Join-Path $modsRoot "ChaoticCEO.Link.dll"
$buildNumberFile = Join-Path $RepoRoot "build_number.txt"

if (-not (Test-Path -LiteralPath $modsLocal)) {
    throw "Installed DLL not found: $modsLocal. Build Release first."
}

if (-not $Version) {
    [xml] $proj = Get-Content -LiteralPath $csproj
    $ns = @{ msb = "http://schemas.microsoft.com/developer/msbuild/2003" }
    $public = Select-Xml -Xml $proj -XPath "//msb:PublicVersion" -Namespace $ns
    if (-not $public) {
        $public = Select-Xml -Xml $proj -XPath "//PublicVersion"
    }
    if ($public) {
        $Version = [string] $public.Node.InnerText
    }
    if (-not $Version) {
        $verNode = Select-Xml -Xml $proj -XPath "//msb:Version" -Namespace $ns
        if (-not $verNode) {
            $verNode = Select-Xml -Xml $proj -XPath "//Version"
        }
        if ($verNode) {
            $Version = [string] $verNode.Node.InnerText
        }
    }
}

if (-not $Version) {
    throw "Could not resolve public version from $csproj"
}

$compile = "0"
if (Test-Path -LiteralPath $buildNumberFile) {
    $compile = (Get-Content -LiteralPath $buildNumberFile -Raw).Trim()
}

$folderName = "$Version+$compile"
$destDir = Join-Path $archiveRoot $folderName
New-Item -ItemType Directory -Force -Path $destDir | Out-Null
New-Item -ItemType Directory -Force -Path $toolsDir | Out-Null

$destDll = Join-Path $destDir "ChaoticCEO.Link.dll"
Copy-Item -LiteralPath $modsLocal -Destination $destDll -Force
$coreSrc = Join-Path $modsRoot "Dependencies\ChaoticCEO.Core.dll"
if (Test-Path -LiteralPath $coreSrc) {
    $coreDestDir = Join-Path $destDir "Dependencies"
    New-Item -ItemType Directory -Force -Path $coreDestDir | Out-Null
    Copy-Item -LiteralPath $coreSrc -Destination (Join-Path $coreDestDir "ChaoticCEO.Core.dll") -Force
}
$brainSrc = Join-Path $modsRoot "Brain"
if (Test-Path -LiteralPath $brainSrc) {
    $brainDest = Join-Path $destDir "Brain"
    New-Item -ItemType Directory -Force -Path $brainDest | Out-Null
    Copy-Item -Path (Join-Path $brainSrc "*") -Destination $brainDest -Force
}

$hash = (Get-FileHash -LiteralPath $destDll -Algorithm SHA256).Hash.ToLowerInvariant()
$gitSha = ""
try {
    $gitSha = (& git -C $RepoRoot rev-parse HEAD 2>$null)
    if ($LASTEXITCODE -ne 0) {
        $gitSha = ""
    }
} catch {
    $gitSha = ""
}

$manifest = [ordered]@{
    version   = $Version
    compile   = $compile
    folder    = $folderName
    sha256    = $hash
    builtAt   = (Get-Date).ToString("o")
    gitSha    = "$gitSha"
    sourceDll = $modsLocal
}
$manifestPath = Join-Path $destDir "manifest.json"
$manifest | ConvertTo-Json | Set-Content -LiteralPath $manifestPath -Encoding UTF8

$toolNames = @(
    "soak_judge.py",
    "soak_walk.py",
    "soak_regress.py",
    "soak_regress_matrix.json",
    "Regress-Soak.py",
    "Walk-Soak.py",
    "Judge-Soak.py",
    "Check-SoakWall.py",
    "Check-SoakLog.py",
    "soak_harness.py",
    "hub_monitor.py",
    "sidecar.py",
    "Report-HubBugs.py"
)
$scriptDir = Join-Path $RepoRoot "script"
foreach ($name in $toolNames) {
    $src = Join-Path $scriptDir $name
    if (Test-Path -LiteralPath $src) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $toolsDir $name) -Force
    }
}

if ($MarkLatestGood) {
    Set-Content -LiteralPath (Join-Path $archiveRoot "latest-good.txt") -Value $folderName -Encoding UTF8
}

Write-Host "dll.archived folder=$folderName sha256=$hash tools=$toolsDir"
exit 0
