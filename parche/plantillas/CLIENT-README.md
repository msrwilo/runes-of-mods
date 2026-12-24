# Runes of Magic — Client Patch (game version @VER@)

Modern graphics for the old Runes of Magic client. Unzip **over your game folder** (the one that contains `Resource\`), replacing files.
**Back up your `Resource\Client.exe` and `Resource\client.config.ini` first.**

## What is inside
| File | What it does |
|---|---|
| `Resource\Client.exe` | Patched client (x64). Runs on DirectX 12 through a translation layer, per-object dynamic lights (spells, crystals, portals, lamps light up walls and ground), soft shadows, night/atmosphere changes, Xbox controller support, performance counters. |
| `Resource\RuneVisual.ini` | Options of the new effects. Keep `Backend=runesofmods`; the `dx12` renderer needs AMD files that are not in this package and is not tested. `HD=0`: no HD textures are included. |
| `Resource\interface\worldmap\*`, `Resource\texture\minimap\*` | Right maps for 27 dungeons that showed the world map instead. |
| `Resource\interface\worldxml\*` | Skill book and settings windows. They go together with this `Client.exe`. |
| `Resource\d3d9.dll`, `dxvk.conf` | DXVK (Direct3D 9 → Vulkan). Required. |
| `Resource\nvngx_dlss.dll` | NVIDIA DLSS/DLAA library. Only used on GeForce RTX cards and only if `dlss=1`. |
| `Resource\luces.csv` | The light list: which effect/object emits which colour and radius. Plain text, easy to edit. |
| `Resource\gamepad.ini` | **Native Xbox controller support** (XInput, no Xpadder needed): every button, stick and the camera feel are editable here. |
| `Resource\client.config.ini` | **Default settings = the author's current ones** (DirectX 12 on, DLAA on, far view 4000). Change them in game (graphics panel) or in the file. |
| `Resource\RuneDev.ini` | Your language is kept. Points the client to `127.0.0.1:21002` (a server on the same PC). **Edit `Ip=`** to join someone else's server. |
| `Resource\interface\addons\Rom*` | In-game graphics panel and controller menu/bar layouts (our addons). |
| `Resource\interface\addons\GM-Addon_test, GM_Config, GM_ObjEdit` | Game-master tool addons (only useful if your account is GM). |

## What is new in this release (24 Dec 2026)
- **Fixed:** black screen when starting with DirectX 12.
- **Fixed:** crash when changing zone with an enemy selected (it looked like an endless loading screen).
- **Fixed:** snow and rain no longer fall inside houses, temples and dungeons.
- **Fixed:** 27 dungeons showed the wrong map.
- **New:** weather with lightning, footprints, better water, wind and 3D grass, faster loading (thanks to Drikkel, see `NOTICE.md`).
- **New:** `/graphics` opens the graphics panel (`/graficos` still works), in English, Spanish, Russian and Chinese.
- **New:** Game Master skill book in one tab, with skills of every class.
- The second password is no longer asked.
- The installer keeps the language your client already had.

**Use this client with the matching Server Patch.** Weather sounds are not included, so rain and thunder are silent.

## Native controller support
Plug in an Xbox-type pad and play: left stick moves, right stick turns a smooth camera that follows you (Zelda-style), triggers/bumpers/face
buttons fire your action bars, and **menu mode** turns the sticks into a mouse cursor whenever a window is open (bag, map, shop, dialogs:
A = click, X = right click, B = close). Area spells put the cursor on the enemy; casting turns you toward the target and picks the nearest enemy if none is marked.
`Resource\gamepad.ini` has the button map and sensitivity; `enabled=0` turns it off. The `RomMenuPad` addon adds the pad-friendly menus.

## Install (one click)
1. Have the base game installed (Mupu's release or any ROM client, version @VER@).
2. Unzip this patch anywhere and **double-click `INSTALL.bat`**. Pick your game folder (the one with `Resource` inside). It backs up what it replaces and copies everything.
   No NVIDIA RTX card? It switches DLAA off for you.
3. Start the game. **`UNINSTALL.bat`** puts everything back as it was.

## If something goes wrong
- **Hangs at start / black screen with DLAA:** in `Resource\client.config.ini` set `dlss=0`. Still bad: set `directx 12=0`.
- **Not an RTX card:** set `dlss=0` (everything else still works).
- Logs: `Resource\rom_dx12.log`, `rom_luz.log`. Send them when reporting a bug.
- Restore: put back your backed-up `Client.exe` and `client.config.ini`, and delete `d3d9.dll`.

## Settings you can change (`[runes of mods]` section of `client.config.ini`)
`directx 12` (1/0) · `dlss` (1 = DLAA anti-aliasing, 0 = off) · `far view distance` · `effect cache seconds` · `buffer rename`.
More notes, source diffs and how it was built: https://github.com/msrwilo/runes-of-mods (folder `parche`).
