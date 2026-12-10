# Publica una versión de Runes Of Mods en GitHub (ver docs\PUBLICAR.md).
# Corre las pruebas, compila aparte en dist\app (no toca la carpeta app\ que esté en uso), arma
# RunesOfMods-app.zip, sube a main y crea el release con el zip. Usa el token que git ya tiene guardado.
param([string]$Repo = 'msrwilo/runes-of-mods')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

$version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw 'No encontré <Version> en Directory.Build.props.' }
$etiqueta = "v$version"
Write-Host "Publicando $etiqueta en $Repo"

dotnet run --project src\RunesOfMods.Pruebas -c Release; if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas.' }
if (Test-Path dist) { Remove-Item dist -Recurse -Force }
dotnet publish src\RunesOfMods.App -c Release -o dist\app; if ($LASTEXITCODE -ne 0) { throw 'No compiló.' }
$zip = Join-Path $PWD 'dist\RunesOfMods-app.zip'
Compress-Archive -Path dist\app\* -DestinationPath $zip -Force
if (-not ((Get-Item $zip).Length -gt 1MB)) { throw 'El zip salió demasiado chico.' }

git add -A
if (git status --porcelain) { git commit -q -m "Runes Of Mods $version" }
git push -u origin HEAD:main; if ($LASTEXITCODE -ne 0) { throw 'No pude subir a main.' }

# El release se crea con la herramienta oficial de GitHub (gh), con la sesión que la propia persona inició
# con «gh auth login». Este script no maneja contraseñas ni tokens.
$gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
if (-not $gh -and (Test-Path 'D:\programas\gh\bin\gh.exe')) { $gh = 'D:\programas\gh\bin\gh.exe' }
if (-not $gh) { throw 'Falta gh (GitHub CLI). Instálala e inicia sesión con: gh auth login' }

$notas = (Get-Content NOVEDADES.md -Raw -Encoding utf8) -split '(?m)^## ' | Select-Object -Skip 1 -First 1
$archivoNotas = Join-Path $PWD 'dist\notas.md'
[IO.File]::WriteAllText($archivoNotas, "## $notas", (New-Object Text.UTF8Encoding($false)))
& $gh release create $etiqueta $zip --repo $Repo --title "Runes Of Mods $version" --notes-file $archivoNotas --target main
if ($LASTEXITCODE -ne 0) { throw 'No pude crear el release.' }
Write-Host "Listo: https://github.com/$Repo/releases/tag/$etiqueta"