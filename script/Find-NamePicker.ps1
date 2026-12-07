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

foreach ($BaType in $types) {
    if ($BaType.Name -eq "NamePicker" -or $BaType.FullName -match "NamePicker") {
        Write-Output $BaType.FullName
        foreach ($BaMember in $BaType.GetMethods([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
            if ($BaMember.Name -match "Name|Random|Set|Apply|Confirm|Submit") {
                $parms = ($BaMember.GetParameters() | ForEach-Object { $_.ParameterType.Name + " " + $_.Name }) -join ", "
                Write-Output ("  METHOD {0} {1}({2})" -f $BaMember.ReturnType.Name, $BaMember.Name, $parms)
            }
        }
    }
}
