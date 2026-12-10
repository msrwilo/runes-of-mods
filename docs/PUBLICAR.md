# Publicar una versión

La app se actualiza sola: al abrirse pregunta a GitHub por el **último release** de este repositorio. Si su etiqueta (`v0.16.0`) es mayor que la versión instalada y trae el archivo `RunesOfMods-app.zip`, muestra el botón «Actualizar».

## Pasos
1. Sube el número en `Directory.Build.props` (`<Version>`) y anota los cambios arriba de `NOVEDADES.md`.
2. `compilar.bat` (corre las pruebas y compila en `app\`).
3. `powershell -File publicar.ps1`: arma `RunesOfMods-app.zip` con el contenido de `app\`, sube los cambios a `main`, crea el release `vX.Y.Z` y le adjunta el zip. Necesita la herramienta `gh` de GitHub con la sesión iniciada (`gh auth login`); el script no maneja contraseñas ni tokens.

## Qué lleva el zip y qué no
Lleva solo el programa (`app\`). Los ajustes, la bitácora y los respaldos viven en `datos\` y la actualización nunca los toca.

## Cuidado
- Una etiqueta menor o igual a la instalada no actualiza a nadie.
- El zip tiene que traer `RunesOfMods.exe`; si no, la app lo rechaza.
- Los ejecutables del juego (`Client.exe`...) **no** van aquí: son de Runewaker/Gameforge.