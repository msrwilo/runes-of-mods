# Runes of Magic patch — notes, source differences and packaging

This folder documents the **game-side** work (client, server, data) that ships as three zip packages on the forums
(not on GitHub: they contain Runewaker/Gameforge binaries and data). The GitHub repo holds only what is ours.

| Package | Contents | Built by |
|---|---|---|
| `ROM-Client-Patch-<ver>.zip` | patched `Client.exe`, DXVK `d3d9.dll`, DLSS library, default config, `luces.csv`, gamepad, our addons | `armar_paquetes.py` |
| `ROM-Server-Patch-<ver>.zip` | patched `Zone.exe` and `Master.exe`, zone inis, repaired `data.fdb`, Lua, controller list | `armar_paquetes.py` |
| `ROM-Database-<ver>.zip` | pristine SQL Server backups, no accounts or edits | `armar_paquetes.py` |

`plantillas/` has the English README of each package. `fuentes/` has the C++ work: **new files whole** (`fuentes/nuevos`, ours)
and **unified diffs** against the original release (`fuentes/diffs`). `fuentes/INDEX.md` lists them, including the files we changed
(the only ones left are NVIDIA SDK headers, which are NVIDIA's and are not redistributed: download them from NVIDIA).

## What we changed, by area
- **Graphics** (`Libraries/Rune Engine/...`): `RomDLSS.cpp/.h` (NVIDIA NGX / DLAA), `RomLuz.h` (per-object dynamic lights fed by `luces.csv`),
  `RomSombra.h` (shadows), `RomPerf.cpp/.h` (frame/perf counters), DirectX 12 present path, shader edits.
- **Input** (`Client/.../WorldFrames/RomGamePad.h`): Xbox controller through XInput, `gamepad.ini`.
- **Server** (`Server/NetGameServer/...`): zone-change wait (`Global::_ChangeZoneDelay`, `ZoneRequest` files) used by the Runes Of Mods app.
  Since 24 Dec 2026 every way of changing zone requests a closed one (`RoM_GetZoneToGo`, `RoM_SendToLocalWait`), `Master.exe` does it at login
  (`RoM_WaitRoleZone`), zones share their object tables (`RoM_ShareData`), and the Arcane Arena keeps the real character apart (`RoM_ArenaKeepReal`).
- **Black screen with DirectX 12**: own flip chain, `RomDX12_Presenta` in `RomDLSS.cpp`.
- **Data**: repaired zone maps (zones 35–38, 181–189, 254–256), GM Lua helpers, difficulty Lua (untested).

## The merged tree (`fuentes/mezcla`)
The binaries of 24 Dec 2026 are built from our source **merged with parts of Drikkel's [Runes of Magic Dev](https://github.com/Drikkel/RunesOfMagicDev)**
(weather particles, lightning, water, wind, grass, faster loading). That merged tree is not published here: get their source from their repository.
`fuentes/mezcla` has only **our fixes on top of it**, each as a diff against the file right before the fix, so they are notes to follow, not a set to apply on Mupu's release:
- **Crash when changing zone** with an enemy selected: `GM_ObjEdit.cpp` kept using a sprite that no longer existed.
- **Snow and rain under roofs**: `RomTecho.h` measures the highest thing around the camera with rays; a fine grid near it and a coarse one far away (`ROMTECHO2`).
- **Game Master skills** (`ROMGM`): `RD_Check.cxx` skips class, weapon and arrow requirements only for the GM class with GM permission.
- **Second password**: `CGameMain::CheckSecondPassword` always answers yes.

## Rebuild
1. Get the original release (Release by Mupu, source `SourceCodeVS2019`) and apply the diffs: `git apply` each file of `fuentes/diffs` inside `SourceCodeVS2019`
   (turn off `core.autocrlf`: the diffs keep the exact bytes; checked on 24 Dec 2026, all of them apply), then copy `nuevos/` over it. Build with Visual Studio 2019+ (x64 Release) as in Mupu's guides.
2. NVIDIA NGX SDK headers are **not** included (their license forbids it): download the DLSS SDK from NVIDIA and place it in `SDK\nvngx`.
3. `python -I generar_diffs.py` regenerates `fuentes/` from a working tree + dated backups; `python -I armar_paquetes.py <game-version>` builds the zips into `E:\Games\ROM\paquetes` (edit the paths at the top).

Licenses: our code MIT (see repo `LICENSE`). Third-party notes in `plantillas/NOTICE.md`.
