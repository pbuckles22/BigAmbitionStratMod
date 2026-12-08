param(
    [Parameter(Mandatory = $true)][string]$From,
    [Parameter(Mandatory = $true)][string]$To,
    [string]$Root = ""
)

if ([string]::IsNullOrEmpty($Root)) {
    $Root = Split-Path -Parent $PSScriptRoot
}

$paths = @(
    (Join-Path $Root "src\ChaoticCEO.Tests"),
    (Join-Path $Root "tests")
)

foreach ($dir in $paths) {
    if (-not (Test-Path $dir)) { continue }
    Get-ChildItem -Path $dir -Recurse -Include *.cs,*.py |
        ForEach-Object {
            $text = [IO.File]::ReadAllText($_.FullName)
            if ($text.Contains($From)) {
                $next = $text.Replace($From, $To)
                [IO.File]::WriteAllText($_.FullName, $next)
                Write-Output ("bumped " + $_.FullName)
            }
        }
}
