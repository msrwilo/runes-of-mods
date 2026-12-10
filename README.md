# Runes Of Mods

Lanzador y herramientas para jugar **Runes of Magic** en tu propia PC con un servidor privado: enciende la base de datos y los servicios, abre las zonas que pide el juego, y deja editar la tienda, las festividades, los personajes y los addons desde una sola ventana, en español, inglés, ruso y chino.

> **Este repositorio solo tiene el código de Runes Of Mods.** No incluye el juego, el servidor, sus datos ni el código fuente de Runewaker/Gameforge, y no los vamos a incluir. Tú pones tu copia del juego y del servidor.

*English: see [README.en.md](README.en.md).*

## Capturas
Capturas con datos de ejemplo (la app real muestra tus personajes, zonas y tienda).

| Inicio | Zonas |
|---|---|
| ![Inicio](docs/capturas/inicio.png) | ![Zonas](docs/capturas/zonas.png) |
| **Tienda** | **Personajes** |
| ![Tienda](docs/capturas/tienda.png) | ![Personajes](docs/capturas/personajes.png) |
| **Festividades** | **Addons** |
| ![Festividades](docs/capturas/festividades.png) | ![Addons](docs/capturas/addons.png) |

## Qué hace
- **Inicio:** un interruptor para encender y apagar todo (SQL Server, servicios del servidor, zona de tu personaje) y abrir el juego.
- **Zonas:** abre las zonas que el juego pide al cruzar (también al entrar a una mazmorra) y cierra las vacías.
- **Personajes, Conexiones, Tienda, Festividades, Addons:** lectura y edición con respaldo previo de lo que se escribe en la base o en los archivos.
- **Bitácora:** todo lo que hizo, en frases claras.
- **Se actualiza sola:** al abrirse revisa el último release de este repositorio y, si hay versión nueva, aparece un botón «Actualizar».

## Qué necesitas
- Windows 10 u 11 (64 bits).
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download) y WebView2 (viene con Windows 11).
- SQL Server Express con las bases del servidor, y tu servidor de Runes of Magic ya funcionando. La instalación guiada para PC nuevas está pendiente: [docs/PENDIENTES.md](docs/PENDIENTES.md).

## Cómo instalarlo
1. Baja `RunesOfMods-app.zip` del [último release](../../releases/latest).
2. Descomprímelo en una carpeta `RunesOfMods\app` y agrega un archivo vacío `compilar.bat` en `RunesOfMods` (la app lo usa para saber dónde vive; se cambiará por algo mejor).
3. Abre `app\RunesOfMods.exe` y sigue la preparación.

## Cómo compilarlo
Necesitas el SDK de .NET 10. Desde la carpeta del repositorio:

```
compilar.bat
```

Corre las pruebas (`src\RunesOfMods.Pruebas`) y deja el programa en `app\`. Mapa del código: [docs/MAPA-DEL-CODIGO.md](docs/MAPA-DEL-CODIGO.md). Cómo traducir: [TRADUCIR.md](TRADUCIR.md). Cómo publicar una versión: [docs/PUBLICAR.md](docs/PUBLICAR.md).

## Contribuir
Cualquier persona (o IA) puede modificarlo. Cambios chicos y probados: corre `compilar.bat` antes de abrir un pull request. El código y sus comentarios están en español; los textos de la interfaz salen de `src/interfaz/idiomas/*.json`.

## Licencia
MIT, solo para el código de este repositorio ([LICENSE](LICENSE)). Runes of Magic es de Runewaker/Gameforge.