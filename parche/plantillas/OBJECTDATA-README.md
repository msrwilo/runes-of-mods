# Runes of Magic — ObjectData database (editor workbench), game version @VER@

**Optional.** Playing and hosting do **not** need this. It is the database behind Mupu's *ObjectEdit* tool (items, NPCs, spells, quests, strings),
in its original state, with none of our edits. The game itself reads `Resource\fdb\data.fdb`, not this database.

- Easiest: double-click `RESTORE-DATABASES.bat`. Or by hand: `databases\ObjectEdit.bak` → restore as database `ObjectData` (about 5 GB once restored).
```sql
RESTORE DATABASE [ObjectData] FROM DISK = N'C:\path\databases\ObjectEdit.bak' WITH REPLACE, STATS = 5;
```
The server databases (accounts, world, global, import, logs) are in the separate **ROM-Database** package.
