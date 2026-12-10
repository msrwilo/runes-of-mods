@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
set "PYTHONIOENCODING=utf-8"
rem Runes Of Mods: pone al dia las listas de zonas del GM con el orden de Server\Controller\RAServerController.xml.
rem Corre: tabla maestra -> habilidad de teletransporte del GM -> lista del plugin de GM. No toca el XML.
rem Necesita Python 3, sqlcmd y SQL Server prendido. Como agregar una zona: LEEME.md (en esta misma carpeta).

python armar_maestra.py || goto error
python generar_habilidad_gm.py || goto error
python generar_plugin_gm.py || goto error
echo.
echo LISTO. La habilidad del GM entra al prender el servidor o con  /gm ? reloadplot ; el plugin, al recargar la interfaz.
echo La pestana Zonas de Runes Of Mods lee el XML directo: no hace falta nada.
exit /b 0

:error
echo.
echo ERROR: algo fallo arriba. No se siguio con los pasos que faltaban.
exit /b 1
