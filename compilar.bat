@echo off
chcp 65001 >nul
setlocal
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
cd /d "%~dp0"

rem Runes Of Mods: compila, corre las pruebas y deja el programa en app\
rem El resultado completo queda en datos\compilacion\ultima.txt (lo lee Claude).

if not exist datos\compilacion mkdir datos\compilacion
set "LOG=datos\compilacion\ultima.txt"
set "RESULTADO=BIEN"

echo === Compilación %date% %time% === > "%LOG%"
echo.
echo  Compilando Runes Of Mods. Espera un momento...
echo.

where dotnet >> "%LOG%" 2>&1 || (set "RESULTADO=FALTA_DOTNET" & goto fin)
dotnet --list-sdks >> "%LOG%" 2>&1

tasklist /FI "IMAGENAME eq RunesOfMods.exe" 2>nul | find /I "RunesOfMods.exe" >nul && (set "RESULTADO=APP_ABIERTA" & goto fin)

echo. >> "%LOG%"
echo === Pruebas === >> "%LOG%"
dotnet run --project src\RunesOfMods.Pruebas -c Release >> "%LOG%" 2>&1 || (set "RESULTADO=FALLARON_PRUEBAS" & goto fin)

echo. >> "%LOG%"
echo === Programa === >> "%LOG%"
dotnet publish src\RunesOfMods.App -c Release -o app >> "%LOG%" 2>&1 || (set "RESULTADO=NO_COMPILO" & goto fin)

rem Historial con git local, si está instalado. El mensaje lo deja Claude en datos\compilacion\mensaje.txt
where git >nul 2>&1 || (echo git no está instalado: sin historial >> "%LOG%" & goto fin)
if not exist .git git init -q >> "%LOG%" 2>&1
if exist datos\compilacion\mensaje.txt (
  git add -A >> "%LOG%" 2>&1
  git -c user.name="Runes Of Mods" -c user.email="runesofmods@atlas.local" commit -q -F datos\compilacion\mensaje.txt >> "%LOG%" 2>&1
  move /Y datos\compilacion\mensaje.txt datos\compilacion\mensaje-usado.txt >nul
)

:fin
echo. >> "%LOG%"
echo RESULTADO=%RESULTADO% >> "%LOG%"
echo.
if "%RESULTADO%"=="BIEN"             echo  Listo. El programa quedó en la carpeta app. Avísale a Claude.
if "%RESULTADO%"=="FALTA_DOTNET"     echo  No encontré .NET. Instálalo y vuelve a intentar.
if "%RESULTADO%"=="APP_ABIERTA"      echo  Runes Of Mods está abierto. Ciérralo desde la bandeja con Salir y vuelve a intentar.
if "%RESULTADO%"=="FALLARON_PRUEBAS" echo  Fallaron las pruebas. Avísale a Claude; el detalle está guardado.
if "%RESULTADO%"=="NO_COMPILO"       echo  No compiló. Avísale a Claude; el detalle está guardado.
echo.
pause
