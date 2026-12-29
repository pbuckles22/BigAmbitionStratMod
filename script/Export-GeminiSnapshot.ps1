<#
.SYNOPSIS
  Export a Gemini repo pack as 4 priority files under the upload budget.

.DESCRIPTION
  Cleans doc/gemini/ root (keeps README.md, dropzone/, cache/).
  Emits at most 4 files, each <= 250 KB:
    feature branch: 00_BRANCH_DELTA.diff, 00_INDEX_AND_STATUS.txt,
                    01_PROD_CODE.txt, 02_SCRIPTS_AND_DOCS.txt
    -OnlyMain:      00_INDEX_AND_STATUS.txt, 01_PROD_CODE.txt,
                    02_SCRIPTS_AND_DOCS.txt, and 03_TESTS.txt only with -IncludeTests
  Content that does not fit is listed at the end of that file.
  -OnlyMain dumps main once and skips the diff.
  Fails if any file exceeds 250 KB, combined text exceeds 1,000 KB,
  more than 4 pack files are written, or src/ChaoticCEO is missing.

.EXAMPLE
  powershell -File script/Export-GeminiSnapshot.ps1
  powershell -File script/Export-GeminiSnapshot.ps1 -OnlyMain
  powershell -File script/Export-GeminiSnapshot.ps1 -IncludeTests
#>
[CmdletBinding()]
param(
    [int]$SplitMaxKB = 250,
    [int]$TotalMaxKB = 1000,
    [int]$MaxFiles = 4,
    [string]$DiffBase = "origin/main",
    [switch]$OnlyMain,
    [switch]$IncludeTests,
    [string]$OutDir = "doc/gemini"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Get-RelPath {
    param(
        [string]$Root,
        [string]$FullPath
    )
    return $FullPath.Substring($Root.Length).TrimStart("\", "/").Replace("\", "/")
}

function Test-ExcludedRelPath {
    param([string]$RelPath)
    $norm = $RelPath.Replace("\", "/")
    if ($norm -match '(^|/)(\.decompiled|\.cursor|\.github|\.pytest_cache|\.vscode|bin|obj|TestResults|\.git|\.dll-archive|Library|Temp|Logs|node_modules|Packages|Managed)(/|$)') {
        return $true
    }
    if ($norm -match '(^|/)doc/(handoff|gemini)(/|$)') {
        return $true
    }
    if ($norm -match '\.(log|csv|sqlite|sqlite3|bin|hsg|dll|exe|pdb|zip|7z|rar|png|jpg|jpeg|gif|webp|mp4|pdf|ico|cache|user|suo)$') {
        return $true
    }
    $leaf = [System.IO.Path]::GetFileName($norm)
    if ($leaf -eq ".env" -or $leaf -like ".env.*" -or $leaf -like "*credentials*") {
        return $true
    }
    if ($leaf -eq "build_number.txt" -or $leaf -like "Gemini_Snapshot*") {
        return $true
    }
    return $false
}

function Get-EligibleFiles {
    param([string]$Root)
    $rows = New-Object System.Collections.Generic.List[System.IO.FileInfo]
    foreach ($file in @(Get-ChildItem -LiteralPath $Root -Recurse -File -Force)) {
        $rel = Get-RelPath -Root $Root -FullPath $file.FullName
        if (-not (Test-ExcludedRelPath -RelPath $rel)) {
            $rows.Add($file)
        }
    }
    return $rows
}

function Write-Utf8File {
    param(
        [string]$Path,
        [string]$Text,
        [System.Text.Encoding]$Encoding
    )
    [System.IO.File]::WriteAllText($Path, $Text, $Encoding)
}

function Get-ByteCount {
    param(
        [string]$Text,
        [System.Text.Encoding]$Encoding
    )
    if ([string]::IsNullOrEmpty($Text)) {
        return 0
    }
    return $Encoding.GetByteCount($Text)
}

function Get-FittingPrefix {
    param(
        [string]$Text,
        [int]$MaxBytes,
        [System.Text.Encoding]$Encoding
    )
    if ((Get-ByteCount -Text $Text -Encoding $Encoding) -le $MaxBytes) {
        return $Text
    }
    $low = 0
    $high = $Text.Length
    while ($low -lt $high) {
        $mid = [int](($low + $high + 1) / 2)
        $slice = $Text.Substring(0, $mid)
        if ((Get-ByteCount -Text $slice -Encoding $Encoding) -le $MaxBytes) {
            $low = $mid
        }
        else {
            $high = $mid - 1
        }
    }
    if ($low -le 0) {
        return ""
    }
    return $Text.Substring(0, $low)
}

function Write-CappedFile {
    param(
        [string]$Path,
        [System.Collections.Generic.List[string]]$Blocks,
        [System.Collections.Generic.List[string]]$Labels,
        [int]$MaxBytes,
        [System.Collections.Generic.List[string]]$Written,
        [System.Text.Encoding]$Encoding
    )
    $body = New-Object System.Text.StringBuilder
    $omitted = New-Object System.Collections.Generic.List[string]
    $footerReserve = 2048
    $packLimit = [Math]::Max(80, $MaxBytes - $footerReserve)
    for ($i = 0; $i -lt $Blocks.Count; $i++) {
        $block = $Blocks[$i]
        $label = if ($i -lt $Labels.Count) { $Labels[$i] } else { "block-$i" }
        $next = $body.ToString() + $block
        if ((Get-ByteCount -Text $next -Encoding $Encoding) -le $packLimit) {
            [void]$body.Append($block)
            continue
        }
        if ($body.Length -eq 0) {
            $remain = [Math]::Max(0, $packLimit - 80)
            $prefix = Get-FittingPrefix -Text $block -MaxBytes $remain -Encoding $Encoding
            [void]$body.Append($prefix)
            [void]$body.Append("`n<!-- truncated $label -->`n")
            $omitted.Add("$label (truncated)")
            continue
        }
        $omitted.Add($label)
    }
    if ($omitted.Count -gt 0) {
        $shown = New-Object System.Collections.Generic.List[string]
        foreach ($item in $omitted) {
            if ($shown.Count -ge 40) {
                break
            }
            $shown.Add($item)
        }
        $footer = "`n<!-- omitted " + $omitted.Count + " item(s): " + ($shown -join ", ")
        if ($omitted.Count -gt $shown.Count) {
            $footer += ", ..."
        }
        $footer += " -->`n"
        while ($shown.Count -gt 0 -and (Get-ByteCount -Text ($body.ToString() + $footer) -Encoding $Encoding) -gt $MaxBytes) {
            $shown.RemoveAt($shown.Count - 1)
            $footer = "`n<!-- omitted " + $omitted.Count + " item(s): " + ($shown -join ", ") + ", ... -->`n"
        }
        if ((Get-ByteCount -Text ($body.ToString() + $footer) -Encoding $Encoding) -le $MaxBytes) {
            [void]$body.Append($footer)
        }
    }
    Write-Utf8File -Path $Path -Text $body.ToString() -Encoding $Encoding
    $Written.Add($Path)
}

function Add-FileBlocks {
    param(
        [string]$Root,
        [System.IO.FileInfo[]]$Files,
        [System.Collections.Generic.List[string]]$Blocks,
        [System.Collections.Generic.List[string]]$Labels
    )
    foreach ($file in $Files) {
        if ($null -eq $file) {
            continue
        }
        $rel = Get-RelPath -Root $Root -FullPath $file.FullName
        $content = [System.IO.File]::ReadAllText($file.FullName)
        $Blocks.Add("<file path=`"$rel`">`n$content`n</file>`n")
        $Labels.Add($rel)
    }
}

function Get-GitText {
    param([string[]]$GitArgs)
    $output = & git @GitArgs 2>$null
    if ($null -eq $output) {
        return ""
    }
    if ($output -is [System.Array]) {
        return ($output -join "`n")
    }
    return [string]$output
}

function Get-PriorityNames {
    param([string]$DiffBase)
    $names = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($text in @(
        (Get-GitText -GitArgs @("diff", "--name-only", "$DiffBase...HEAD")),
        (Get-GitText -GitArgs @("diff", "--name-only", "--cached")),
        (Get-GitText -GitArgs @("diff", "--name-only")),
        (Get-GitText -GitArgs @("ls-files", "--others", "--exclude-standard"))
    )) {
        foreach ($line in @($text -split "`n")) {
            $clean = $line.Trim().Replace("\", "/")
            if (-not [string]::IsNullOrWhiteSpace($clean)) {
                [void]$names.Add($clean)
            }
        }
    }
    return $names
}

function Sort-PriorityFiles {
    param(
        [string]$Root,
        $Files,
        $PriorityNames
    )
    return @($Files | Sort-Object @{
        Expression = {
            $rel = Get-RelPath -Root $Root -FullPath $_.FullName
            if ($PriorityNames.Contains($rel)) { 0 } else { 1 }
        }
    }, FullName)
}

$repoRoot = (Get-GitText -GitArgs @("rev-parse", "--show-toplevel")).Trim()
if ([string]::IsNullOrWhiteSpace($repoRoot)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
}
$repoRoot = [System.IO.Path]::GetFullPath($repoRoot)
$branch = (Get-GitText -GitArgs @("rev-parse", "--abbrev-ref", "HEAD")).Trim()
$sourceRoot = $repoRoot
$tempWorktree = $null
$utf8NoBom = New-Object System.Text.UTF8Encoding $false
$maxBytes = $SplitMaxKB * 1024
$writtenFiles = New-Object System.Collections.Generic.List[string]
$failed = $false

Push-Location $repoRoot
try {
    if ($OnlyMain -and $branch -ne "main") {
        $tempWorktree = Join-Path ([System.IO.Path]::GetTempPath()) ("gemini-main-" + [guid]::NewGuid().ToString("N"))
        & git worktree add --detach $tempWorktree main | Out-Null
        $sourceRoot = [System.IO.Path]::GetFullPath($tempWorktree)
        $branch = "main"
    }

    $outPath = Join-Path $repoRoot $OutDir
    $dropzone = Join-Path $outPath "dropzone"
    $cache = Join-Path $outPath "cache"
    if (-not (Test-Path $outPath)) { New-Item -ItemType Directory -Path $outPath | Out-Null }
    if (-not (Test-Path $dropzone)) { New-Item -ItemType Directory -Path $dropzone | Out-Null }
    if (-not (Test-Path $cache)) { New-Item -ItemType Directory -Path $cache | Out-Null }

    Get-ChildItem -Path $outPath -File | Where-Object { $_.Name -ne "README.md" } | Remove-Item -Force

    $priorityNames = Get-PriorityNames -DiffBase $DiffBase

    if (-not $OnlyMain -and $branch -ne "main") {
        $committed = Get-GitText -GitArgs @("diff", "$DiffBase...HEAD", "--", ".", ":!doc/handoff", ":!.cursor", ":!.decompiled")
        $staged = Get-GitText -GitArgs @("diff", "--cached", "--", ".", ":!doc/handoff", ":!.cursor", ":!.decompiled")
        $unstaged = Get-GitText -GitArgs @("diff", "--", ".", ":!doc/handoff", ":!.cursor", ":!.decompiled")
        $untracked = Get-GitText -GitArgs @("ls-files", "--others", "--exclude-standard")
        $deltaBlocks = New-Object System.Collections.Generic.List[string]
        $deltaLabels = New-Object System.Collections.Generic.List[string]
        $deltaBlocks.Add("# Branch Delta: $branch vs $DiffBase`n# Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')`n`n")
        $deltaLabels.Add("delta-header")
        $deltaBlocks.Add("## Unstaged (git diff)`n$unstaged`n`n")
        $deltaLabels.Add("unstaged")
        $deltaBlocks.Add("## Staged (git diff --cached)`n$staged`n`n")
        $deltaLabels.Add("staged")
        foreach ($rel in @($untracked -split "`n")) {
            $clean = $rel.Trim()
            if ([string]::IsNullOrWhiteSpace($clean) -or (Test-ExcludedRelPath -RelPath $clean)) {
                continue
            }
            $full = Join-Path $repoRoot ($clean.Replace("/", "\"))
            if (-not (Test-Path -LiteralPath $full)) {
                continue
            }
            $deltaBlocks.Add("## Untracked $clean`n<file path=`"$clean`">`n$([System.IO.File]::ReadAllText($full))`n</file>`n")
            $deltaLabels.Add("untracked:$clean")
        }
        $deltaBlocks.Add("## Committed ($DiffBase...HEAD)`n$committed`n")
        $deltaLabels.Add("committed")
        Write-CappedFile -Path (Join-Path $outPath "00_BRANCH_DELTA.diff") -Blocks $deltaBlocks -Labels $deltaLabels -MaxBytes $maxBytes -Written $writtenFiles -Encoding $utf8NoBom
    }

    $allFiles = @(Get-EligibleFiles -Root $sourceRoot)
    $dirListing = (($allFiles | ForEach-Object { Get-RelPath -Root $sourceRoot -FullPath $_.FullName }) | Sort-Object) -join "`n"
    $gitStatus = Get-GitText -GitArgs @("status", "-sb")
    $gitLog = Get-GitText -GitArgs @("log", "-n", "10", "--oneline")
    $indexBlocks = New-Object System.Collections.Generic.List[string]
    $indexLabels = New-Object System.Collections.Generic.List[string]
    $indexBlocks.Add(@"
<repository_index generated="$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" branch="$branch">
<git_status>
$gitStatus
</git_status>
<recent_commits>
$gitLog
</recent_commits>
</repository_index>

"@)
    $indexLabels.Add("index-header")
    $statusDocNames = @("PM_PLAN.md", "AGENT_HANDOFF.md", "doc/PROJECT_STATUS.md", "doc/requirements/game-api.md")
    $statusFiles = @()
    foreach ($name in $statusDocNames) {
        $statusFiles += @($allFiles | Where-Object { (Get-RelPath -Root $sourceRoot -FullPath $_.FullName) -eq $name })
    }
    Add-FileBlocks -Root $sourceRoot -Files $statusFiles -Blocks $indexBlocks -Labels $indexLabels
    $indexBlocks.Add("<directory_structure>`n$dirListing`n</directory_structure>`n")
    $indexLabels.Add("directory_structure")
    Write-CappedFile -Path (Join-Path $outPath "00_INDEX_AND_STATUS.txt") -Blocks $indexBlocks -Labels $indexLabels -MaxBytes $maxBytes -Written $writtenFiles -Encoding $utf8NoBom

    $prodFiles = @(Sort-PriorityFiles -Root $sourceRoot -Files @($allFiles | Where-Object { (Get-RelPath -Root $sourceRoot -FullPath $_.FullName) -match '^src/ChaoticCEO/.*\.(cs|csproj)$' }) -PriorityNames $priorityNames)
    if ($prodFiles.Count -eq 0) {
        Write-Error "src/ChaoticCEO/ is missing from the Gemini dump."
        $failed = $true
    }
    else {
        $prodBlocks = New-Object System.Collections.Generic.List[string]
        $prodLabels = New-Object System.Collections.Generic.List[string]
        Add-FileBlocks -Root $sourceRoot -Files $prodFiles -Blocks $prodBlocks -Labels $prodLabels
        Write-CappedFile -Path (Join-Path $outPath "01_PROD_CODE.txt") -Blocks $prodBlocks -Labels $prodLabels -MaxBytes $maxBytes -Written $writtenFiles -Encoding $utf8NoBom
    }

    $scriptFiles = @(Sort-PriorityFiles -Root $sourceRoot -Files @($allFiles | Where-Object {
        $rel = Get-RelPath -Root $sourceRoot -FullPath $_.FullName
        ($rel -match '^script/.*\.(py|ps1|json)$') -or
        ($rel -match '^doc/requirements/.*\.md$' -and $rel -ne 'doc/requirements/game-api.md')
    }) -PriorityNames $priorityNames)
    $scriptBlocks = New-Object System.Collections.Generic.List[string]
    $scriptLabels = New-Object System.Collections.Generic.List[string]
    Add-FileBlocks -Root $sourceRoot -Files $scriptFiles -Blocks $scriptBlocks -Labels $scriptLabels
    if ($IncludeTests) {
        $testFiles = @(Sort-PriorityFiles -Root $sourceRoot -Files @($allFiles | Where-Object {
            $rel = Get-RelPath -Root $sourceRoot -FullPath $_.FullName
            ($rel -match '^src/ChaoticCEO\.Tests/.*\.cs$') -or ($rel -match '^tests/.*\.py$')
        }) -PriorityNames $priorityNames)
        if ($OnlyMain -or $branch -eq "main") {
            $testBlocks = New-Object System.Collections.Generic.List[string]
            $testLabels = New-Object System.Collections.Generic.List[string]
            Add-FileBlocks -Root $sourceRoot -Files $testFiles -Blocks $testBlocks -Labels $testLabels
            Write-CappedFile -Path (Join-Path $outPath "03_TESTS.txt") -Blocks $testBlocks -Labels $testLabels -MaxBytes $maxBytes -Written $writtenFiles -Encoding $utf8NoBom
        }
        else {
            Add-FileBlocks -Root $sourceRoot -Files $testFiles -Blocks $scriptBlocks -Labels $scriptLabels
        }
    }
    Write-CappedFile -Path (Join-Path $outPath "02_SCRIPTS_AND_DOCS.txt") -Blocks $scriptBlocks -Labels $scriptLabels -MaxBytes $maxBytes -Written $writtenFiles -Encoding $utf8NoBom

    Write-Host ""
    Write-Host "=== Gemini Snapshot Ready ($OutDir) ==="
    Write-Host ("  {0,-40} {1,10}" -f "File", "KB")
    $totalBytes = 0
    $hasOversize = $false
    foreach ($wf in $writtenFiles) {
        $item = Get-Item $wf
        $kb = [math]::Round($item.Length / 1KB, 1)
        $totalBytes += $item.Length
        $flag = ""
        if ($item.Length -gt $maxBytes) {
            $hasOversize = $true
            $flag = " OVER"
        }
        Write-Host ("  {0,-40} {1,10}{2}" -f $item.Name, $kb, $flag)
    }
    $totalKB = [math]::Round($totalBytes / 1KB, 1)
    Write-Host ("  {0,-40} {1,10} ({2} files)" -f "TOTAL", $totalKB, $writtenFiles.Count)

    if ($writtenFiles.Count -gt $MaxFiles) {
        Write-Host "FAIL: file count $($writtenFiles.Count) exceeds the $MaxFiles-file upload cap."
        $failed = $true
    }
    if ($writtenFiles.Count -ne 4 -and -not ($OnlyMain -or $branch -eq "main")) {
        Write-Host "FAIL: feature-branch dump must emit 4 files."
        $failed = $true
    }
    if ($totalKB -gt $TotalMaxKB) {
        Write-Host "FAIL: total size $totalKB KB exceeds the $TotalMaxKB KB upload budget."
        $failed = $true
    }
    if ($hasOversize) {
        Write-Host "FAIL: one or more files exceed $SplitMaxKB KB."
        $failed = $true
    }
    $prodChunk = @($writtenFiles | Where-Object { [System.IO.Path]::GetFileName($_) -eq "01_PROD_CODE.txt" })
    if ($prodChunk.Count -eq 0) {
        Write-Host "FAIL: src/ChaoticCEO/ file is missing."
        $failed = $true
    }
}
finally {
    Pop-Location
    if ($tempWorktree -and (Test-Path $tempWorktree)) {
        & git worktree remove --force $tempWorktree | Out-Null
    }
}

if ($failed) {
    exit 1
}
