param(
    [string]$GameManaged = "C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed"
)

$BaDll = Join-Path $GameManaged "BigAmbitions.dll"
$BaAsm = [Reflection.Assembly]::LoadFrom($BaDll)
try {
    $types = $BaAsm.GetTypes()
}
catch [System.Reflection.ReflectionTypeLoadException] {
    $types = $_.Exception.Types | Where-Object { $_ -ne $null }
}

$pattern = "Intro|Tutorial|Narrative|Continue|StoryText|Opening|Monologue|Cutscene|Dialogue|DialogText|NewGame|Uncle"
foreach ($BaType in $types) {
    if ($BaType.FullName -match $pattern) {
        Write-Output $BaType.FullName
    }
}
