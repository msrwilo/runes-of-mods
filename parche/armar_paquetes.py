"""Builds the three release packages for the forums (zip, outside GitHub).
Usage:  python -I armar_paquetes.py <game-version> [folder]   e.g.  python -I armar_paquetes.py 7.x.x-r2
        [folder]: optional, holds addons/<Name> folders to ship instead of the installed ones (work in progress stays out)
Output: E:\\Games\\ROM\\paquetes\\  (+ SHA256SUMS.txt).  Nothing is modified in the game folders; files are only read."""
import os, sys, time, zipfile, hashlib, glob
ROM = r"E:\Games\ROM"; RES = ROM + r"\Resource"; SRV = ROM + r"\Server"
OUT = ROM + r"\paquetes"; HERE = os.path.dirname(os.path.abspath(__file__))
VER = sys.argv[1] if len(sys.argv) > 1 else "UNKNOWN"
HELD = sys.argv[2] if len(sys.argv) > 2 else ""
NVLIC = ROM + r"\Original\SourceCodeVS2019\SDK\nvngx\LICENSE.txt"
os.makedirs(OUT, exist_ok=True)
OWN_ADDONS = ["RomBarrasLayout", "RomGraficos", "RomMapaBarras", "RomMenuPad", "RomVista",
              "GM_Config", "GM_ObjEdit", "GM-Addon_test"]

INST = os.path.join(HERE, "instalador")
def inst(*names): return [(os.path.join(INST, n), n) for n in names]

def tree(base, sub):
    for r, _, fs in os.walk(os.path.join(base, sub)):
        for f in fs: yield os.path.join(r, f)

def build(name, items, texts):
    """items: (disk path, path inside zip); texts: (path inside zip, text)."""
    z = os.path.join(OUT, name + ".zip")
    with zipfile.ZipFile(z, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for src, arc in items:
            if not os.path.isfile(src): raise SystemExit("MISSING: " + src)
            if arc.lower().endswith((".xml", ".lua", ".ini")):
                raw = open(src, "rb").read()
                if b"E:\\Games\\ROM" in raw:   # never ship the author's folders: placeholder, filled in by the installer
                    raw = raw.replace(b"E:\\Games\\ROM", b"{GAME_FOLDER}")
                    zf.writestr(name + "/" + arc.replace("\\", "/"), raw); continue
            zf.write(src, name + "/" + arc.replace("\\", "/"))
        for arc, t in texts: zf.writestr(name + "/" + arc, t.encode("utf-8"))
    print(name, round(os.path.getsize(z) / 1048576), "MB,", len(items), "files")
    return z

def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""): h.update(b)
    return h.hexdigest()

def read_text(p): return open(os.path.join(HERE, p), encoding="utf-8").read().replace("@VER@", VER)

# ---- 1. client patch -------------------------------------------------------------------------
cl = [(RES + "\\" + f, "Resource\\" + f) for f in
      ["Client.exe", "d3d9.dll", "dxvk.conf", "nvngx_dlss.dll", "gamepad.ini", "luces.csv", "client.config.ini", "RuneDev.ini"]]
for a in OWN_ADDONS:
    base = HELD if HELD and os.path.isdir(os.path.join(HELD, "addons", a)) else os.path.join(RES, "interface")
    for p in tree(base, "addons\\" + a): cl.append((p, "Resource\\interface\\" + os.path.relpath(p, base)))
# dungeon maps repaired on 23 Dec 2026 (the game shipped the world map in their place)
FIXED = time.mktime(time.strptime("2026-12-22", "%Y-%m-%d"))
for sub in ("interface\\worldmap", "texture\\minimap"):
    for p in tree(RES, sub):
        if os.path.getmtime(p) > FIXED: cl.append((p, os.path.relpath(p, ROM)))
WORLDXML = [(RES + "\\interface\\worldxml\\" + f, "Resource\\interface\\worldxml\\" + f) for f in
            ["skillbook.lua", "skillbook.xml", "skillbookgm.lua", "skillbookgm.xml", "skillbookgm_datos.lua", "sys_settings.lua", "sys_settings.xml", "worldxml.toc"]]
cl += WORLDXML   # Client.exe and these files go together
cl.append((NVLIC, "LICENSES\\NVIDIA-DLSS-SDK-LICENSE.txt"))
cl.append((os.path.join(HERE, "plantillas", "AMD-FIDELITYFX-LICENSE.txt"), "LICENSES\\AMD-FIDELITYFX-LICENSE.txt"))
cl += inst("INSTALL.bat", "install.ps1", "UNINSTALL.bat", "uninstall.ps1")
c = build("ROM-Client-Patch-" + VER, cl, [("README.md", read_text("plantillas/CLIENT-README.md")),
                                           ("NOTICE.md", read_text("plantillas/NOTICE.md")),
                                           ("Resource/RuneVisual.ini", "; Runes Of Mods: options taken from Drikkel's Runes of Magic Dev\r\n[Renderer]\r\nBackend=runesofmods\r\n[Textures]\r\nHD=0\r\n[Display]\r\nMaxFPS=0\r\n")])

# ---- 2. server + shared data patch ----------------------------------------------------------------
sv = [(SRV + "\\Zone.exe", "Server\\Zone.exe"), (SRV + "\\Master.exe", "Server\\Master.exe"), (SRV + "\\Controller\\RAServerController.xml", "Server\\Controller\\RAServerController.xml"),
      (SRV + "\\DataCenter.ini", "Server\\DataCenter.ini"), (RES + "\\fdb\\data.fdb", "Resource\\fdb\\data.fdb")]   # festivals are left to the app: no disabletag_*.ini here
for p in glob.glob(SRV + "\\Zone_*.ini"): sv.append((p, "Server\\" + os.path.basename(p)))
for f in ["01887.lua", "gm_habilidades.lua", "gm_tab.lua", "gm_velocidad.lua", "itemcreator.lua",
          "zz_runesofmods_dificultad.lua", "zz_runesofmods_zonas.lua"]: sv.append((RES + "\\luascript\\" + f, "Resource\\luascript\\" + f))
sv += WORLDXML
sv += inst("INSTALL.bat", "install.ps1", "UNINSTALL.bat", "uninstall.ps1")
s = build("ROM-Server-Patch-" + VER, sv, [("README.md", read_text("plantillas/SERVER-README.md")), ("NOTICE.md", read_text("plantillas/NOTICE.md"))])

# ---- 3. clean database -------------------------------------------------------------------------------
db = [(p, "databases\\" + os.path.basename(p)) for p in glob.glob(ROM + r"\Original\SQL\databases\*.bak") if not p.endswith("ObjectEdit.bak")]
db += [(p, "scripts\\" + os.path.basename(p)) for p in glob.glob(ROM + r"\Original\SQL\scripts\*.sql")]
db += inst("RESTORE-DATABASES.bat", "restore-databases.ps1")
d = build("ROM-Database-" + VER, db, [("README.md", read_text("plantillas/DATABASE-README.md"))])

o = build("ROM-Database-ObjectData-" + VER, [(ROM + r"\Original\SQL\databases\ObjectEdit.bak", "databases\\ObjectEdit.bak")] + inst("RESTORE-DATABASES.bat", "restore-databases.ps1"),
          [("README.md", read_text("plantillas/OBJECTDATA-README.md"))])

with open(os.path.join(OUT, "SHA256SUMS.txt"), "w") as f:
    for z in (c, s, d, o): f.write(f"{sha(z)}  {os.path.basename(z)}\n")
print(open(os.path.join(OUT, "SHA256SUMS.txt")).read())
