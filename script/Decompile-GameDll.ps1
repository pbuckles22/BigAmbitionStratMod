param(
    [string]$GameManaged = "C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed",
    [string]$Assembly = "BigAmbitions.dll",
    [switch]$All,
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $PSScriptRoot
$BaseOut = Join-Path $Root ".decompiled"

if ($All) {
    $dlls = Get-ChildItem -Path $GameManaged -Filter "BigAmbitions*.dll" | Sort-Object Name
    if ($dlls.Count -eq 0) {
        Write-Error "No BigAmbitions*.dll found in: $GameManaged"
        exit 1
    }
    $totalFiles = 0
    foreach ($BaDll in $dlls) {
        $stem = [IO.Path]::GetFileNameWithoutExtension($BaDll.Name)
        $target = Join-Path $BaseOut $stem
        if (Test-Path $target) {
            Remove-Item -Recurse -Force $target
        }
        New-Item -ItemType Directory -Force -Path $target | Out-Null
        Write-Output "Decompiling $($BaDll.Name) -> $target"
        ilspycmd -p -o $target $BaDll.FullName
        if ($LASTEXITCODE -ne 0) {
            exit $LASTEXITCODE
        }
        $count = (Get-ChildItem -Path $target -Recurse -Filter *.cs).Count
        $totalFiles += $count
        Write-Output "  $($BaDll.Name): $count C# files"
    }
    Write-Output "Done: $totalFiles C# files across $($dlls.Count) assemblies in $BaseOut"
    exit 0
}

if ([string]::IsNullOrEmpty($OutDir)) {
    $stem = [IO.Path]::GetFileNameWithoutExtension($Assembly)
    $OutDir = Join-Path $BaseOut $stem
}

$BaDll = Join-Path $GameManaged $Assembly
if (-not (Test-Path $BaDll)) {
    Write-Error "Game DLL not found: $BaDll"
    exit 1
}

if (Test-Path $OutDir) {
    Remove-Item -Recurse -Force $OutDir
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

Write-Output "Decompiling $BaDll -> $OutDir"
ilspycmd -p -o $OutDir $BaDll
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$count = (Get-ChildItem -Path $OutDir -Recurse -Filter *.cs).Count
Write-Output "Done: $count C# files in $OutDir"
