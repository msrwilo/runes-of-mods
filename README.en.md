# Runes Of Mods

Launcher and tools to play **Runes of Magic** on your own PC with a private server: it starts the database and services, opens the zones the game asks for, and lets you edit the shop, festivals, characters and addons from one window, in Spanish, English, Russian and Chinese.

> **This repository only contains the Runes Of Mods code.** It does not include the game, the server, their data or Runewaker/Gameforge source code, and it never will. You bring your own copy of the game and server.

*Español: [README.md](README.md).*

## Screenshots
Screenshots use sample data (the real app shows your own characters, zones and shop).

| Home | Zones |
|---|---|
| ![Inicio](docs/capturas/inicio.png) | ![Zonas](docs/capturas/zonas.png) |
| **Shop** | **Characters** |
| ![Tienda](docs/capturas/tienda.png) | ![Personajes](docs/capturas/personajes.png) |
| **Festivals** | **Addons** |
| ![Festividades](docs/capturas/festividades.png) | ![Addons](docs/capturas/addons.png) |

## What it does
- **Home:** one switch to start/stop everything (SQL Server, server services, your character's zone) and launch the game.
- **Zones:** opens the zones the game requests when you cross (including dungeon entrances) and closes empty ones.
- **Characters, Connections, Shop, Festivals, Addons:** read and edit, with a backup before anything is written to the database or files.
- **Log:** everything it did, in plain sentences.
- **Self-updating:** on start it checks this repository's latest release and shows an "Update" button when a newer version exists.

## Requirements
- Windows 10 or 11 (64-bit).
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download) and WebView2 (included in Windows 11).
- SQL Server Express with the server databases, and a working Runes of Magic server. Guided setup for fresh PCs is still pending: [docs/PENDIENTES.md](docs/PENDIENTES.md) (Spanish).

## Install
1. Download `RunesOfMods-app.zip` from the [latest release](../../releases/latest).
2. Unzip it anywhere (for example into a folder called `RunesOfMods\app`). Nothing else to set up.
3. Run `RunesOfMods.exe` and follow the setup. Direct link: https://github.com/msrwilo/runes-of-mods/releases/latest/download/RunesOfMods-app.zip

## Build
You need the .NET 10 SDK. From the repository folder:

```
compilar.bat
```

It runs the tests (`src\RunesOfMods.Pruebas`) and leaves the program in `app\`. Code map: [docs/MAPA-DEL-CODIGO.md](docs/MAPA-DEL-CODIGO.md) (Spanish). Translating: [TRADUCIR.md](TRADUCIR.md). Releasing: [docs/PUBLICAR.md](docs/PUBLICAR.md).

## Contributing
Anyone (or any AI) may modify it. Small, tested changes: run `compilar.bat` before opening a pull request. Code and comments are in Spanish; UI text lives in `src/interfaz/idiomas/*.json`.

## License
MIT, for the code in this repository only ([LICENSE](LICENSE)). Runes of Magic belongs to Runewaker/Gameforge.