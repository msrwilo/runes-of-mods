# Runes of Magic — Server + Game-Data Patch (game version @VER@)

For people who **host** a server (usually on their own PC). Unzip **over your game/server folder** (the one that contains `Resource\` and `Server\`).
Install the **Database** package first (see `ROM-Database`), then this one, then the Client patch.

## What is inside
| File | What it does |
|---|---|
| `Server\Zone.exe` | Patched zone server. Adds a wait when changing zone so a zone can be opened on demand: the **Runes Of Mods** app writes a request, starts the zone, then lets players through. |
| `Server\Zone_*.ini` | Zone definitions: zones 35–38 (Cluhiss, Enoh, Vortis, Zacehs islands) and dungeons 181–189, 254–256 now have maps. |
| `Server\Controller\RAServerController.xml` | Process list for the server controller. **Paths assume `E:\Games\ROM`: edit them.** |
| `Server\DataCenter.ini` | Auction tax and boot options of the data-center service. |
| `Resource\fdb\data.fdb` | Game data with the repaired zones/maps. **Players need the same file** (it is the same `Resource` folder for client and server). |
| `Resource\luascript\zz_runesofmods_zonas.lua` | Zone and teleport logic used by the app. |
| `Resource\luascript\zz_runesofmods_dificultad.lua` | Easy/Hard difficulty prompt for dungeons. **Untested in game.** |
| `Resource\luascript\gm_*.lua`, `itemcreator.lua`, `01887.lua` | GM helpers (speed buttons, skills, item creation). |
| `Resource\interface\worldxml\*` | Skill-book and settings UI tweaks. |

## Install (3 steps)
1. Restore the databases from the **Database** package (SQL Server Express, instance `SQLEXPRESS`).
2. Unzip this patch over the folder; keep a copy of your old `Zone.exe` first (`Zone.exe` → `Zone.exe.orig`).
3. Start the server (controller service / Monitor), or use the **Runes Of Mods** app (GitHub link below), which does it for you.

## Known limits (honest list)
- The first-zone mushroom dungeon next to Howling Mountains does not open from the teleport menu.
- The GM teleport menu does not match all zones.
- Multi-difficulty dungeons do not ask Easy/Hard yet.
- Settings assume one PC (`127.0.0.1`). Before opening to the internet read the security notes: GM commands are on and the GM password check is off in the shipped config.
Notes, source diffs and build instructions: https://github.com/msrwilo/runes-of-mods (folder `parche`).
