param(
    [Parameter(Mandatory = $true)]
    [string]$TypeName,
    [string]$GameManaged = "C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed",
    [string]$Assembly = "BigAmbitions.dll"
)

$BaDll = Join-Path $GameManaged $Assembly
$BaAsm = [Reflection.Assembly]::LoadFrom($BaDll)
try {
    $types = $BaAsm.GetTypes()
}
catch [System.Reflection.ReflectionTypeLoadException] {
    $types = $_.Exception.Types | Where-Object { $_ -ne $null }
}

$BaType = $types | Where-Object { $_.FullName -eq $TypeName } | Select-Object -First 1
if (-not $BaType) {
    Write-Error "Type not found: $TypeName"
    exit 1
}

Write-Output "TYPE $($BaType.FullName)"
Write-Output "BASE $($BaType.BaseType.FullName)"
foreach ($BaMember in $BaType.GetMethods([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
    $parms = ($BaMember.GetParameters() | ForEach-Object { $_.ParameterType.Name + " " + $_.Name }) -join ", "
    Write-Output ("METHOD {0} {1}({2})" -f $BaMember.ReturnType.Name, $BaMember.Name, $parms)
}
foreach ($BaMember in $BaType.GetProperties([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
    Write-Output ("PROP {0} {1}" -f $BaMember.PropertyType.Name, $BaMember.Name)
}
foreach ($BaMember in $BaType.GetFields([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
    Write-Output ("FIELD {0} {1}" -f $BaMember.FieldType.Name, $BaMember.Name)
}
