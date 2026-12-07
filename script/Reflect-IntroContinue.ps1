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

foreach ($name in @(
        "Intro.IntroToGameTransition",
        "Intro.IntroCharacterCustomizer",
        "UI.MainMenu.NewGamePanel",
        "UI.MainMenu.NewGameModeButton",
        "UI.Monologues.MonologueUI"
    )) {
    $BaType = $types | Where-Object { $_.FullName -eq $name } | Select-Object -First 1
    if (-not $BaType) {
        Write-Output "MISSING $name"
        continue
    }
    Write-Output "==== $name ===="
    foreach ($BaMember in $BaType.GetMethods([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
        $parms = ($BaMember.GetParameters() | ForEach-Object { $_.ParameterType.Name + " " + $_.Name }) -join ", "
        Write-Output ("METHOD {0} {1}({2})" -f $BaMember.ReturnType.Name, $BaMember.Name, $parms)
    }
    foreach ($BaMember in $BaType.GetFields([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
        Write-Output ("FIELD {0} {1}" -f $BaMember.FieldType.Name, $BaMember.Name)
    }
    foreach ($BaMember in $BaType.GetProperties([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
        Write-Output ("PROP {0} {1}" -f $BaMember.PropertyType.Name, $BaMember.Name)
    }
}

# Buttons / continue-named members under Intro.*
Write-Output "==== Intro.* Continue-ish ===="
foreach ($BaType in $types) {
    if ($BaType.FullName -notmatch "^Intro\.") { continue }
    foreach ($BaMember in $BaType.GetMethods([Reflection.BindingFlags]"Instance,Static,Public,NonPublic,DeclaredOnly")) {
        if ($BaMember.Name -match "Continue|Skip|Start|Click|Next") {
            Write-Output ("{0}.{1}" -f $BaType.FullName, $BaMember.Name)
        }
    }
}
