# Runes of Magic — Server + Game-Data Patch (game version @VER@)

For people who **host** a server (usually on their own PC). Unzip **over your game/server folder** (the one that contains `Resource\` and `Server\`).
Install the **Database** package first (see `ROM-Database`), then this one, then the Client patch.

## What is inside
| File | What it does |
|---|---|
| `Server\Zone.exe` | Patched zone server. Adds a wait when changing zone so a zone can be opened on demand: the **Runes Of Mods** app writes a request, starts the zone, then lets players through. |
| `Server\Master.exe` | Patched login server: if your character was saved in a zone that is off, it opens that zone instead of sending you to zone 1. |
| `Server\Zone_*.ini` | Zone definitions: zones 35–38 (Cluhiss, Enoh, Vortis, Zacehs islands) and dungeons 181–189, 254–256 now have maps, plus the zones that had no file. |
| `Server\Controller\RAServerController.xml` | Process list for the server controller. The installer fills in **your** game folder (no drive or path is assumed). |
| `Server\DataCenter.ini` | Auction tax and boot options of the data-center service. |
| `Resource\fdb\data.fdb` | Game data with the repaired zones/maps and the NPCs and monsters that were blank in those islands and dungeons. **Players need the same file** (it is the same `Resource` folder for client and server). |
| `Resource\luascript\zz_runesofmods_zonas.lua` | Zone and teleport logic used by the app. |
| `Resource\luascript\zz_runesofmods_dificultad.lua` | Easy/Hard difficulty prompt for dungeons. **Untested in game.** |
| `Resource\luascript\gm_*.lua`, `itemcreator.lua`, `01887.lua` | GM helpers (speed buttons, skills, item creation). |
| `Resource\interface\worldxml\*` | Skill-book and settings UI tweaks. |

## What is new in this release (24 Dec 2026)
- **Zones open by themselves everywhere:** portals both ways, home, guild castle, battlegrounds, dungeons (also the mushroom dungeon) and login. A closed zone is requested and the player waits for it. The **Runes Of Mods** app must be running: it is what starts the zone.
- **Zone messages** in English, Spanish, Russian and Chinese.
- **Less memory:** zone servers share their object tables.
- **Arcane Arena (448) no longer empties the character.** What you win inside is not kept.
- **Crash fixed** when a zone closes; crash dumps are small and only the last 10 are kept.
- **Game Master:** skills of every class, without class, weapon or arrow requirements.
- **The second password is no longer asked** (shop, mail, auction, trade). Know this before you invite other people.
- Festival files are no longer shipped: turn festivals on in the app, which now covers every language.

Install the matching Client Patch too: `Client.exe`, `Zone.exe` and `data.fdb` go together. **Back up your databases before updating.**

## Install
1. **Databases:** unzip the **ROM-Database** package, double-click `RESTORE-DATABASES.bat` (needs SQL Server, any instance name; it never overwrites a database that exists).
2. **This patch:** unzip it and double-click `INSTALL.bat`, pick your game folder. It backs up every file it replaces. `UNINSTALL.bat` undoes it.
3. **Start it:** easiest with the **Runes Of Mods** app (it starts the server, opens zones and fixes the process list for you):
   https://github.com/msrwilo/runes-of-mods/releases/latest
**Hosting for other people is still manual, exactly as in Mupu's release.** Creating the SQL login `romuser`, opening ports and the firewall,
the server list and account creation are done the way Mupu's server guide describes (this pack does not change that part). Everything above only
adds the patched files and the clean data on top of Mupu's setup.

## Known limits (honest list)
- Zones 184–186, 189 and 254–256 open almost empty, and islands 35–38 lack part of their content: it was never finished in the original data.
- Guild war (402) needs a second server and is not tested. The GM teleport menu in English, Russian and Chinese is not tested in game.
- Multi-difficulty dungeons do not ask Easy/Hard yet.
- Settings assume one PC (`127.0.0.1`). Before opening to the internet read the security notes: GM commands are on and the GM password check is off in the shipped config.
Notes, source diffs and build instructions: https://github.com/msrwilo/runes-of-mods (folder `parche`).
