# Derler ve testi çalıştırır. -Install verilirse DLL'i oyunun BepInEx\plugins klasörüne kopyalar.
param(
    [switch]$Install,
    [string]$Game = 'E:\SteamLibrary\steamapps\common\Valheim',
    [string]$BepInEx = "$env:APPDATA\Thunderstore Mod Manager\DataFolder\Valheim\cache\denikson-BepInExPack_Valheim\5.4.2360\BepInExPack_Valheim\BepInEx\core"
)
$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$managed = "$Game\valheim_Data\Managed"
$bin = "$PSScriptRoot\bin"
New-Item -ItemType Directory -Force $bin | Out-Null

& $csc /nologo /codepage:65001 /out:"$bin\MarkTest.exe" "$PSScriptRoot\Mark.cs" "$PSScriptRoot\MarkTest.cs"
if ($LASTEXITCODE) { throw 'Test derlenemedi' }
& "$bin\MarkTest.exe"
if ($LASTEXITCODE) { throw 'Test başarısız' }
$art = Get-ChildItem "$PSScriptRoot\art" -Filter *.png | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }

$refs = @(Get-ChildItem $managed -Filter *.dll | Where-Object { $_.Name -match '^(mscorlib|netstandard|System|System\.Core|assembly_.*|UnityEngine.*|SoftReferenceableAssets|Splatform|gui_framework)\.dll$' } | ForEach-Object { "/r:$($_.FullName)" })
$refs += "/r:$BepInEx\BepInEx.dll", "/r:$BepInEx\0Harmony.dll"
$src = 'Mark.cs', 'Art.cs', 'Items.cs', 'Spells.cs', 'Plugin.cs' | ForEach-Object { "$PSScriptRoot\$_" }
& $csc /nologo /noconfig /nostdlib /codepage:65001 /optimize /target:library /out:"$bin\Runebook.dll" $refs $art $src
if ($LASTEXITCODE) { throw 'Mod derlenemedi' }
"Derlendi: $bin\Runebook.dll"

if ($Install) {
    if (!(Test-Path "$Game\BepInEx\core\BepInEx.dll")) { throw 'Oyunda BepInEx kurulu değil' }
    Copy-Item "$bin\Runebook.dll" "$Game\BepInEx\plugins\Runebook.dll" -Force
    'Oyuna kopyalandı.'
}
