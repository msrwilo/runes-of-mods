# Runes of Magic — Clean Databases (game version @VER@)

Pristine SQL Server backups from the original release (dated 2020-10-28). **No characters, accounts or edits of ours.**
Create your own account after restoring.

| Backup | Database | Used by |
|---|---|---|
| `ROM_Account.bak` | `ROM_Account` | logins |
| `ROM_World.bak` | `ROM_World` | characters, items, guilds, zones |
| `ROM_Global.bak` | `ROM_GlobalDB` | NPC placement |
| `ROM_Import.bak` | `ROM_ImportDB` | diamond shop, bonuses |
| `ROM_WorldLog.bak` | `ROM_WorldLog` | logs |
| *(ObjectEdit.bak)* | `ObjectData` | editor workbench: separate optional package `ROM-Database-ObjectData`, not needed to play |

## Restore (one click)
Unzip, then double-click **`RESTORE-DATABASES.bat`**. It restores every `.bak` it finds into your installed SQL Server instance (SQLEXPRESS if present, otherwise the default or any other one; or pass `-Instance`) and **skips any database that already exists**. Manual way, if you prefer:

Install SQL Server Express (any instance name works), then in SSMS or `sqlcmd`, for each file:
```sql
RESTORE DATABASE [ROM_World] FROM DISK = N'C:\path\databases\ROM_World.bak' WITH REPLACE, STATS = 5;
```
Use the database names from the table. If a restore complains about file paths, add `WITH MOVE '<logical name>' TO '<your path>'`
(list them with `RESTORE FILELISTONLY FROM DISK = N'...'`). Then create the SQL users the server expects (`romuser`), as in Mupu's server guide.
The shop and festival data we organised are done by the Runes Of Mods app after the databases exist.
