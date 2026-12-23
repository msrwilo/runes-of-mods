# Publica una versión de Runes Of Mods en GitHub (ver docs\PUBLICAR.md).
# Corre las pruebas, compila aparte en dist\app (no toca la carpeta app\ que esté en uso), arma
# RunesOfMods-app.zip, sube a main y crea el release con el zip. Usa el token que git ya tiene guardado.
param([string]$Repo = 'msrwilo/runes-of-mods', [switch]$Estable)
$ErrorActionPreference = 'Stop'
if (-not $Estable) { throw 'Solo se publica cuando Wilo dice que hay version estable. Corre con -Estable.' }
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

# Revisión antes de subir: nada incompleto, vacío ni personal llega a GitHub.
git add -A
$vacios = git ls-files | Where-Object { (Test-Path $_) -and ((Get-Item $_).Length -eq 0) -and ($_ -notmatch '(^|/)\.gitkeep$') }
if ($vacios) { throw "Hay archivos vacios (incompletos), no se publica: $($vacios -join ', ')" }
$prohibidos = git ls-files | Where-Object { $_ -match '^(datos|dist|app)/|(^|/)(bin|obj)/' -or $_ -match '\.(log|pdb)$' }
if ($prohibidos) { throw "Hay archivos que no se publican: $($prohibidos -join ', ')" }
$personal = git grep -n -I -E '[A-Z]:\\Users\\the_s|lafortalezaceramica@|gho_[A-Za-z0-9]{20}' -- . ':!publicar.ps1'
if ($personal) { throw "Hay datos personales o tokens: $personal" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [IO.Compression.ZipFile]::OpenRead($zip); $tieneExe = $z.Entries | Where-Object FullName -eq 'RunesOfMods.exe'; $z.Dispose()
if (-not $tieneExe) { throw 'El zip no trae RunesOfMods.exe.' }
if (git status --porcelain) { git commit -q -m "Runes Of Mods $version" }
# Lo que se sube tiene que compilar solo: se prueba una copia limpia (23 dic 2026: faltaban archivos por el .gitignore).
$limpio = Join-Path ([IO.Path]::GetTempPath()) "rom-limpio-$([guid]::NewGuid().ToString('N'))"
git clone -q . $limpio; if ($LASTEXITCODE -ne 0) { throw 'No pude sacar la copia limpia.' }
dotnet run --project "$limpio\src\RunesOfMods.Pruebas" -c Release; $mal = $LASTEXITCODE
if ($mal -eq 0) { dotnet build "$limpio\src\RunesOfMods.App" -c Release -v q --nologo; $mal = $LASTEXITCODE }
Remove-Item $limpio -Recurse -Force -ErrorAction SilentlyContinue
if ($mal -ne 0) { throw 'La copia limpia no compila o no pasa las pruebas: no se publica.' }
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
# Verificación final: el release de GitHub debe traer el zip completo.
$sube = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases/tags/$etiqueta" -Headers @{ 'User-Agent' = 'runes-of-mods' }
$asset = $sube.assets | Where-Object name -eq 'RunesOfMods-app.zip'
if (-not $asset -or $asset.size -ne (Get-Item $zip).Length) { throw 'El release quedo incompleto en GitHub: revisalo antes de avisar.' }
Write-Host "Listo: https://github.com/$Repo/releases/tag/$etiqueta"