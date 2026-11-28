param(
    [string] $GameDir,
    [switch] $Uninstall,
    [switch] $Yes,
    [switch] $DetectOnly
)

$ErrorActionPreference = 'Stop'
$AppId = '1274570'
$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
$Pack = Join-Path $Here 'BepInEx'
$ModDll = Join-Path $Here 'DevourMorePlayers.dll'
$BepInExItems = 'BepInEx', 'dotnet', 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version', 'changelog.txt'

function Stop-WithMessage([string] $message) {
    Write-Host ''
    Write-Host "ERREUR : $message" -ForegroundColor Red
    exit 1
}

function Test-GameDir([string] $dir) {
    return $dir -and (Test-Path (Join-Path $dir 'DEVOUR.exe')) -and (Test-Path (Join-Path $dir 'GameAssembly.dll'))
}

function Find-GameDir {
    $steam = $null
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
        $props = Get-ItemProperty -Path $key -ErrorAction SilentlyContinue
        if ($props) { $steam = if ($props.SteamPath) { $props.SteamPath } else { $props.InstallPath } }
        if ($steam) { break }
    }
    if (-not $steam) { return $null }

    $libraries = @($steam)
    $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
    if (Test-Path $vdf) {
        $libraries += Select-String -Path $vdf -Pattern '"path"\s+"([^"]+)"' |
            ForEach-Object { $_.Matches[0].Groups[1].Value -replace '\\\\', '\' }
    }

    foreach ($library in ($libraries | Select-Object -Unique)) {
        $manifest = Join-Path $library "steamapps\appmanifest_$AppId.acf"
        if (-not (Test-Path $manifest)) { continue }
        $match = Select-String -Path $manifest -Pattern '"installdir"\s+"([^"]+)"' | Select-Object -First 1
        if (-not $match) { continue }
        $candidate = Join-Path $library ('steamapps\common\' + $match.Matches[0].Groups[1].Value)
        if (Test-GameDir $candidate) { return $candidate }
    }
    return $null
}

function Get-BuildNumber([string] $coreDll) {
    if (-not (Test-Path $coreDll)) { return 0 }
    $version = (Get-Item $coreDll).VersionInfo.ProductVersion
    if ($version -match 'be\.(\d+)') { return [int] $Matches[1] }
    return 0
}

if (-not $GameDir) { $GameDir = Find-GameDir }
if (-not (Test-GameDir $GameDir) -and -not $Yes) {
    Write-Host 'DEVOUR est introuvable automatiquement.'
    Write-Host 'Dans Steam : clic droit sur DEVOUR > Gérer > Parcourir les fichiers locaux, puis copiez le chemin du dossier.'
    $GameDir = (Read-Host 'Collez ici le chemin du dossier du jeu').Trim('"', ' ')
}
if (-not (Test-GameDir $GameDir)) { Stop-WithMessage "ce dossier ne contient pas DEVOUR.exe : $GameDir" }

Write-Host "Dossier du jeu : $GameDir"
if ($DetectOnly) { exit 0 }

if (Get-Process -Name 'DEVOUR' -ErrorAction SilentlyContinue) { Stop-WithMessage 'DEVOUR est en cours d''exécution. Fermez le jeu puis relancez.' }

if ($Uninstall) {
    $present = $BepInExItems | Where-Object { Test-Path (Join-Path $GameDir $_) }
    if (-not $present) { Write-Host 'Rien à retirer : BepInEx n''est pas installé.'; exit 0 }
    Write-Host 'Seront supprimés du dossier du jeu :'
    $present | ForEach-Object { Write-Host "  $_" }
    Write-Host 'Cela retire BepInEx et tous les mods qu''il chargeait. Les fichiers du jeu ne sont pas touchés.'
    if (-not $Yes -and (Read-Host 'Confirmer ? (O/N)') -notmatch '^[oOyY]') { Write-Host 'Annulé.'; exit 0 }
    foreach ($item in $present) { Remove-Item -LiteralPath (Join-Path $GameDir $item) -Recurse -Force -Confirm:$false }
    Write-Host 'Désinstallation terminée.' -ForegroundColor Green
    exit 0
}

if (-not (Test-Path $ModDll)) { Stop-WithMessage 'DevourMorePlayers.dll est absent. Dézippez toute l''archive avant de lancer l''installateur.' }

$bundled = Get-BuildNumber (Join-Path $Pack 'BepInEx\core\BepInEx.Core.dll')
$installed = Get-BuildNumber (Join-Path $GameDir 'BepInEx\core\BepInEx.Core.dll')
$hasIl2Cpp = Test-Path (Join-Path $GameDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll')

if ($hasIl2Cpp -and $installed -ge $bundled) {
    Write-Host "BepInEx est déjà installé (build $installed) : conservé."
}
else {
    if ($bundled -eq 0) { Stop-WithMessage 'le dossier BepInEx fourni avec l''installateur est absent ou incomplet. Dézippez toute l''archive.' }

    $foreignLoader = (Test-Path (Join-Path $GameDir 'winhttp.dll')) -and -not (Test-Path (Join-Path $GameDir 'BepInEx'))
    if ($foreignLoader) { Stop-WithMessage 'un fichier winhttp.dll est déjà présent sans BepInEx : un autre chargeur de mods est peut-être installé. Rien n''a été modifié.' }

    if ($installed -gt 0 -or (Test-Path (Join-Path $GameDir 'BepInEx\core'))) {
        Write-Host "Remplacement d'un BepInEx plus ancien ou d'une autre variante (les mods et réglages sont conservés)."
        foreach ($old in 'BepInEx\core', 'dotnet') {
            $path = Join-Path $GameDir $old
            if (Test-Path $path) { Remove-Item -LiteralPath $path -Recurse -Force -Confirm:$false }
        }
    }

    Write-Host "Installation de BepInEx (build $bundled)..."
    Copy-Item -Path (Join-Path $Pack '*') -Destination $GameDir -Recurse -Force
}

$plugins = Join-Path $GameDir 'BepInEx\plugins'
New-Item -ItemType Directory -Force $plugins | Out-Null
Copy-Item -LiteralPath $ModDll -Destination $plugins -Force
Write-Host 'DevourMorePlayers installé.'

Write-Host ''
Write-Host 'Installation terminée.' -ForegroundColor Green
Write-Host 'Lancez DEVOUR depuis Steam. Si c''est la première fois avec BepInEx, le démarrage prend'
Write-Host 'une à plusieurs minutes (écran noir ou figé) : ne fermez pas la fenêtre.'
