param(
    [Parameter(Mandatory)] [string] $BepInExZip,
    [string] $Dotnet = 'dotnet',
    [string] $Version = '0.8.0',
    [string] $Stage = (Join-Path ([IO.Path]::GetTempPath()) 'dmp-dist')
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$Name = "DevourMorePlayers-$Version"

function Get-EmbeddedPdbText([string] $dll) {
    $bytes = [IO.File]::ReadAllBytes($dll)
    for ($i = 0; $i -lt $bytes.Length - 8; $i++) {
        if ($bytes[$i] -eq 0x4D -and $bytes[$i + 1] -eq 0x50 -and $bytes[$i + 2] -eq 0x44 -and $bytes[$i + 3] -eq 0x42) {
            $size = [BitConverter]::ToInt32($bytes, $i + 4)
            $stream = New-Object IO.Compression.DeflateStream((New-Object IO.MemoryStream($bytes, ($i + 8), ($bytes.Length - $i - 8))), [IO.Compression.CompressionMode]::Decompress)
            $out = New-Object byte[] $size
            $read = 0
            while ($read -lt $size) { $n = $stream.Read($out, $read, $size - $read); if ($n -le 0) { break }; $read += $n }
            return [Text.Encoding]::UTF8.GetString($out, 0, $read)
        }
    }
    return ''
}

& $Dotnet build (Join-Path $Root 'DevourMorePlayers.csproj') -c Release -v quiet --nologo
if ($LASTEXITCODE -ne 0) { throw 'la compilation a échoué' }
$dll = Join-Path $Root 'bin\Release\DevourMorePlayers.dll'

$raw = [IO.File]::ReadAllBytes($dll)
$haystack = [Text.Encoding]::UTF8.GetString($raw) + [Text.Encoding]::Unicode.GetString($raw) + (Get-EmbeddedPdbText $dll)
$leaks = [regex]::Matches($haystack, '(?i)[A-Z]:\\[\w .\\-]{3,}|\\Users\\|AppData') | ForEach-Object { $_.Value } | Sort-Object -Unique
if ($leaks) { throw "la DLL contient des chemins de cette machine : $($leaks -join ' ; ')" }
'DLL vérifiée : aucun chemin de machine.'

if (Test-Path $Stage) { Remove-Item -LiteralPath $Stage -Recurse -Force -Confirm:$false }
$out = Join-Path $Stage $Name
$files = Join-Path $out 'fichiers'
New-Item -ItemType Directory -Force $files | Out-Null

Expand-Archive -LiteralPath $BepInExZip -DestinationPath (Join-Path $files 'BepInEx')
if (-not (Test-Path (Join-Path $files 'BepInEx\BepInEx\core\BepInEx.Unity.IL2CPP.dll'))) { throw "ce n'est pas une archive BepInEx Unity IL2CPP : $BepInExZip" }

Copy-Item $dll $files
Copy-Item (Join-Path $Root 'installer\Installer.bat'), (Join-Path $Root 'installer\Desinstaller.bat') $out

$utf8Bom = New-Object Text.UTF8Encoding($true)
[IO.File]::WriteAllText((Join-Path $files 'installer.ps1'), [IO.File]::ReadAllText((Join-Path $Root 'installer\installer.ps1')), $utf8Bom)
$notice = [IO.File]::ReadAllText((Join-Path $Root 'INSTALLATION.md')) -replace '(?m)^#+\s*', '' -replace '`', ''
[IO.File]::WriteAllText((Join-Path $out 'LISEZ-MOI.txt'), $notice, $utf8Bom)
Copy-Item (Join-Path $Root 'installer\LICENCE-BepInEx.txt') $out
Copy-Item (Join-Path $Root 'LICENSE') (Join-Path $out 'LICENCE.txt')
[IO.File]::WriteAllText((Join-Path $out 'LICENCES-TIERS.txt'), [IO.File]::ReadAllText((Join-Path $Root 'installer\LICENCES-TIERS.txt')), $utf8Bom)

$dist = Join-Path $Root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$zip = Join-Path $dist "$Name.zip"
if (Test-Path $zip) { Remove-Item -LiteralPath $zip -Force -Confirm:$false }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($out, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)

"Archive : $zip"
"Taille  : {0:N1} Mo" -f ((Get-Item $zip).Length / 1MB)
"SHA-256 : $((Get-FileHash $zip).Hash)"
"Dossier d'assemblage conservé pour les tests : $out"
