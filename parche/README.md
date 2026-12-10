# Runes of Magic patch — notes, source differences and packaging

This folder documents the **game-side** work (client, server, data) that ships as three zip packages on the forums
(not on GitHub: they contain Runewaker/Gameforge binaries and data). The GitHub repo holds only what is ours.

| Package | Contents | Built by |
|---|---|---|
| `ROM-Client-Patch-<ver>.zip` | patched `Client.exe`, DXVK `d3d9.dll`, DLSS library, default config, `luces.csv`, gamepad, our addons | `armar_paquetes.py` |
| `ROM-Server-Patch-<ver>.zip` | patched `Zone.exe`, zone inis, repaired `data.fdb`, Lua, controller list | `armar_paquetes.py` |
| `ROM-Database-<ver>.zip` | pristine SQL Server backups, no accounts or edits | `armar_paquetes.py` |

`plantillas/` has the English README of each package. `fuentes/` has the C++ work: **new files whole** (`fuentes/nuevos`, ours)
and **unified diffs** against the original release (`fuentes/diffs`). `fuentes/INDEX.md` lists them, including the files we changed
(the only ones left are NVIDIA SDK headers, which are NVIDIA's and are not redistributed: download them from NVIDIA).

## What we changed, by area
- **Graphics** (`Libraries/Rune Engine/...`): `RomDLSS.cpp/.h` (NVIDIA NGX / DLAA), `RomLuz.h` (per-object dynamic lights fed by `luces.csv`),
  `RomSombra.h` (shadows), `RomPerf.cpp/.h` (frame/perf counters), DirectX 12 present path, shader edits.
- **Input** (`Client/.../WorldFrames/RomGamePad.h`): Xbox controller through XInput, `gamepad.ini`.
- **Server** (`Server/NetGameServer/...`): zone-change wait (`Global::_ChangeZoneDelay`, `ZoneRequest` files) used by the Runes Of Mods app.
- **Data**: repaired zone maps (zones 35–38, 181–189, 254–256), GM Lua helpers, difficulty Lua (untested).

## Rebuild
1. Get the original release (Release by Mupu, source `SourceCodeVS2019`) and apply the diffs: `git apply --directory=SourceCodeVS2019 diffs/**/*.diff`
   (or `patch -p1`), then copy `nuevos/` over it. Build with Visual Studio 2019+ (x64 Release) as in Mupu's guides.
2. NVIDIA NGX SDK headers are **not** included (their license forbids it): download the DLSS SDK from NVIDIA and place it in `SDK\nvngx`.
3. `python -I generar_diffs.py` regenerates `fuentes/` from a working tree + dated backups; `python -I armar_paquetes.py <game-version>` builds the zips into `E:\Games\ROM\paquetes` (edit the paths at the top).

Licenses: our code MIT (see repo `LICENSE`). Third-party notes in `plantillas/NOTICE.md`.
