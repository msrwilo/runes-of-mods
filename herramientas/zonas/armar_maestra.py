"""Arma la tabla maestra de zonas (zonas_maestra.csv) juntando todas las fuentes que hoy ordenan zonas por su cuenta:
  - ObjectData.ZoneObjectDB (SQL): mapa, zona madre (revzoneid), punto de revivir, si es privada.
  - inventario/zonas_catalogo.csv: categoría de cada zona (funciona, fantasma, ranura vacía...).
  - Server/Controller/RAServerController.xml: región, grupo y nombre que puso Wilo (lo que ordena la pestaña Zonas de la app).
  - interface/addons/GM-Addon_test/db/zones.lua: lista de teletransporte del plugin de GM (categoría y coordenadas).
  - luascript/00538.lua: lista de la habilidad «Transporte de gatito» del GM (TransferLove).
  - nombres en español: data.fdb (string_es.db).
  - zonas_propias.csv (opcional): lo que el juego no trae, sobre todo el punto de llegada de una zona.
EL ORDEN LO DA RAServerController.xml, tal como lo acomodó Wilo: cada zona del XML va en su lugar del XML; una zona que no
está en el XML (instancia que solo está en la base) va justo después de su zona madre. Este script no escribe en el XML.
Solo lee el juego. Escribe zonas_maestra.csv y zonas_maestra_resumen.txt junto a este archivo.
Cómo agregar una zona: LEEME.md.
"""
import csv, os, re, subprocess, sys, collections
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(AQUI, 'lib'))
import stringdb
from fdb_lista import leer_indice
from fdb_compara import contenido

# carpeta del juego: herramientas\zonas está dentro de <juego>\RunesOfMods; se puede cambiar con ROM_CARPETA
ROM = os.environ.get('ROM_CARPETA') or os.path.dirname(os.path.dirname(os.path.dirname(AQUI)))
SQL = os.environ.get('ROM_SQL', r'.\SQLEXPRESS')
BS = chr(92)


def leer_csv(nombre):
    ruta = os.path.join(AQUI, nombre)
    if not os.path.exists(ruta):
        return []
    return [r for r in csv.DictReader(open(ruta, encoding='utf-8-sig'), delimiter=';') if (r.get('zona') or '').strip().isdigit()]

propias = {int(r['zona']): {k: (v or '').strip() for k, v in r.items() if k} for r in leer_csv('zonas_propias.csv')}
print('zonas propias:', len(propias))

# ---------- SQL: ZoneObjectDB ----------
q = ("SET NOCOUNT ON; select guid-750000 as zona, isnull(mapfile,''), isnull(mapname1,''), revzoneid, revx, revy, revz, "
     "isprivatezone, mapcount from ZoneObjectDB where guid between 750000 and 759999 order by guid")
out = subprocess.run(['sqlcmd', '-S', SQL, '-E', '-d', 'ObjectData', '-W', '-h', '-1', '-s', '\t', '-Q', q],
                     capture_output=True, text=True, encoding='utf-8', errors='replace').stdout
zdb = {}
for ln in out.splitlines():
    p = ln.split('\t')
    if len(p) < 9 or not p[0].strip().lstrip('-').isdigit():
        continue
    z = int(p[0])
    zdb[z] = dict(mapfile=p[1].strip(), mapname=p[2].strip(), madre=int(p[3]), revx=p[4], revy=p[5], revz=p[6],
                  privada=p[7].strip() == '1', mapas=int(p[8]))
print('ZoneObjectDB:', len(zdb))
if not zdb:
    sys.exit('ERROR: la base no contestó (ZoneObjectDB vacía). Prende SQL Server (servicio MSSQL$SQLEXPRESS) y vuelve a correr.')

# ---------- catálogo ----------
cat = {int(r['zona']): r for r in csv.DictReader(open(os.path.join(AQUI, 'fuentes', 'zonas_catalogo.csv'), encoding='utf-8-sig'))}

# ---------- controlador ----------
xml = open(os.path.join(ROM, 'Server', 'Controller', 'RAServerController.xml'), encoding='utf-8', errors='replace').read()
ctrl = {}
orden_pareja = []
for n, cl in enumerate(re.findall(r'<Class Type="ServerXML".*?</Class>', xml, re.S)):
    g = lambda k: (re.search(r'Name="%s">([^<]*)<' % k, cl) or [None, ''])[1].strip()
    m = re.search(r'Zone_(\d+)\.ini', g('CmdLine'), re.I)
    reg, grp = g('RegionName'), g('GroupName')
    par = (reg.lower(), grp.lower())
    if par not in [x[0] for x in orden_pareja]:
        orden_pareja.append((par, (reg, grp)))
    reg = next((x for x in [pp[1][0] for pp in orden_pareja] if x.lower() == reg.lower()), reg)
    if m:
        z = int(m.group(1))
        ctrl.setdefault(z, dict(region=reg, grupo=grp, nombre=g('ServerName'), indice=n, apagada=g('Disabled').lower() == 'true'))
regiones = []   # en el orden en que aparecen en el XML
for (r, _), (R_, _) in orden_pareja:
    if r not in [x.lower() for x in regiones]:
        regiones.append(R_)
print('controlador:', len(ctrl), 'zonas; regiones', regiones)

# ---------- plugin GM ----------
# copia del zones.lua original del plugin (el de Resource ya lo genera esta tabla)
zl = open(os.path.join(AQUI, 'fuentes', 'zones-plugin-original.lua'), encoding='utf-8', errors='replace').read()
zl = zl.split('GM_A.zones = zones')[0]
plug = {}          # zona -> categoria, clave, coordenadas
entrada_mundo = {}  # clave de mazmorra -> (zona del mundo, x, y, z): dónde está la puerta en el mundo
categoria = None
zona_actual = None
COORD = r'\{\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*\}'
for ln in zl.splitlines():
    s = ln.split('--')[0] if not ln.strip().startswith('--') else ''
    mc = re.match(r'\s*(UI_[A-Z_]+)\s*=\s*\{', s)
    if mc:
        categoria = mc.group(1).replace('UI_WORLDMAP_', ''); continue
    me = re.match(r'\s*\{\s*(\d+)\s*,\s*(true|false)\s*,\s*"([^"]+)"\s*,\s*\{\{\s*["\']([^"\']+)["\']\s*,\s*' + COORD, s)
    if me:
        z = int(me.group(1)); zona_actual = z
        plug.setdefault(z, dict(cat=categoria, clave=me.group(3), activa=me.group(2) == 'true', x=me.group(5), y=me.group(6), z=me.group(7)))
        continue
    ms = re.match(r'\s*\{\s*["\']([^"\']+)["\']\s*,\s*' + COORD, s)
    if ms and zona_actual is not None and categoria == 'ZONE':
        entrada_mundo.setdefault(ms.group(1), (zona_actual, ms.group(2), ms.group(3), ms.group(4)))
print('plugin:', len(plug), 'zonas;', len(entrada_mundo), 'puertas en el mundo')

# ---------- habilidad del GM (00538.lua) ----------
gm = {}
for m in re.finditer(r'\{\s*"\[([A-Z0-9_ ]+)\]"\s*,\s*(\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)\s*,\s*(-?\d+)', open(os.path.join(AQUI, 'fuentes', '00538-original.lua'), encoding='latin1').read()):
    gm.setdefault(int(m.group(2)), []).append(m.group(1))
print('habilidad GM:', sum(len(v) for v in gm.values()), 'destinos en', len(gm), 'zonas')

# ---------- nombres en español ----------
FDB = os.path.join(ROM, 'Resource', 'fdb', 'data.fdb')
_, idx = leer_indice(FDB)
es = {}
with open(FDB, 'rb') as f:
    i = [x for x in idx if x[0].lower().replace('/', BS) == 'data' + BS + 'string_es.db'][0]
    d, _h = contenido(f, i[3])
    for c, t in stringdb.leer(d):
        es[stringdb.nombre(c)] = t.rstrip(b'\0').decode('utf-8', 'replace').strip()

def nombre_es(clave):
    return es.get(clave) or es.get(clave.upper()) or ''

# ---------- unir ----------
TIPO_PLUG = {'ZONE': 'Zona', 'INSTANCE': 'Instancia', 'CITY': 'Ciudad', 'WORLDINSTANCE': 'Instancia Mundial',
             'BUSINESSINSTANCE': 'Instancia De Evento', 'OTHER': 'Otros'}
def dificultad(z):
    t = ' '.join([ctrl.get(z, {}).get('nombre', ''), plug.get(z, {}).get('clave', '')]).lower()
    if 'difícil' in t or 'dificil' in t or '_hard' in t or ' hard' in t: return 'Difícil'
    if 'fácil' in t or 'facil' in t or '_easy' in t or ' easy' in t: return 'Fácil'
    return ''

zonas = sorted(set(zdb) | set(ctrl) | set(plug) | set(cat) | set(propias))
filas = []
for z in zonas:
    c = cat.get(z, {}); d = zdb.get(z, {}); k = ctrl.get(z); p = plug.get(z)
    categoria_cat = c.get('categoria', '')
    if categoria_cat == '6_ranura_vacia' and not k and not p and z not in propias:
        continue
    clave = p['clave'] if p else ''
    region = k['region'] if k else ''
    tipo = k['grupo'] if k else (TIPO_PLUG.get(p['cat'], '') if p else '')
    # revzoneid: en las instancias es la zona a la que se sale (la «madre»); en las zonas del mundo solo dice dónde se revive
    madre = d.get('madre', -1)
    if madre in (-1, 0, z) or tipo in ('Zona', 'Home', 'Ciudad', 'Servicios'): madre = ''
    nk = k['nombre'] if k else ''
    mb = re.search(r'\[([^\]]+)\]', nk)
    nombre = (mb.group(1).strip() if mb else nk) or nombre_es(clave) or d.get('mapname', '')
    if p:
        llegada, fuente = (p['x'], p['y'], p['z']), 'plugin'
    elif d and (d.get('revx') not in ('0', '0.0', None) and madre == ''):
        llegada, fuente = (d['revx'], d['revy'], d['revz']), 'revivir (base)'
    else:
        llegada, fuente = ('', '', ''), ''
    # clave de nombre que el cliente traduce: la del plugin, o ZONE_<mapname>, o ZONE_<archivo del mapa>
    cands = [clave, 'ZONE_' + d.get('mapname', '').upper().replace(' ', '_'),
             'ZONE_' + os.path.splitext(os.path.basename(d.get('mapfile', '').replace('/', BS).split(BS)[-1]))[0].upper()]
    clave_nombre = next((x for x in cands if x and x != 'ZONE_' and es.get(x) and es[x] != x), '')
    puerta = entrada_mundo.get(clave)
    filas.append(dict(zona=z, propia='', nombre=nombre, clave=clave, clave_nombre=clave_nombre, region=region, tipo=tipo, madre=madre, dificultad=dificultad(z),
        estado=categoria_cat, mapa=d.get('mapfile', ''), privada='sí' if d.get('privada') else '',
        ini='sí' if c.get('ini') == 'True' else '', controlador=('apagada' if k['apagada'] else 'sí') if k else '',
        en_plugin=(p['cat'] if p else ''), en_habilidad_gm=', '.join(gm.get(z, [])),
        llegada_x=llegada[0], llegada_y=llegada[1], llegada_z=llegada[2], fuente_llegada=fuente,
        puerta_zona=puerta[0] if puerta else '', puerta_x=puerta[1] if puerta else '', puerta_y=puerta[2] if puerta else '', puerta_z=puerta[3] if puerta else ''))

MADRE_LUA = {257: 38}   # luascript/20000.lua: Entity Chamber se entra desde la 38
CAMPOS_PROPIOS = ['region', 'tipo', 'madre', 'dificultad', 'nombre', 'clave_nombre', 'puerta_zona', 'puerta_x', 'puerta_y', 'puerta_z']
for f in filas:
    pr = propias.get(f['zona'])
    if not pr:
        continue
    for c in CAMPOS_PROPIOS:
        if c in ('region', 'tipo') and f['zona'] in ctrl:
            continue   # en las zonas del XML, la región y el grupo son los del XML
        if pr.get(c):
            f[c] = int(pr[c]) if c == 'madre' else pr[c]
    if pr.get('llegada_x') and pr.get('llegada_y') and pr.get('llegada_z'):
        f['llegada_x'], f['llegada_y'], f['llegada_z'], f['fuente_llegada'] = pr['llegada_x'], pr['llegada_y'], pr['llegada_z'], 'propia'
    f['propia'] = 'sí'
for f in filas:
    if f['madre'] == '' and f['zona'] in MADRE_LUA:
        f['madre'] = MADRE_LUA[f['zona']]
    if not f['tipo']:
        mp = f['mapa'].lower().replace('/', BS)
        if BS + 'house' + BS in mp: f['tipo'] = 'Casa de jugador'
        elif 'battleground' in mp: f['tipo'] = 'PvP'
        elif 'event_dungeon' in mp: f['tipo'] = 'Instancia De Evento'
        elif 'dungeon' in mp: f['tipo'] = 'Instancia'
    z = f['zona']; d = zdb.get(z, {})
    if f['madre'] != '' and not f['puerta_zona'] and d.get('revx') not in (None, '0', '0.0'):
        f['puerta_zona'], f['puerta_x'], f['puerta_y'], f['puerta_z'] = d['madre'], d['revx'], d['revy'], d['revz']
for f in filas:
    if not f['fuente_llegada']:
        hijos = [zz for zz, dd in zdb.items() if dd['madre'] == f['zona'] and zz != f['zona'] and dd['revx'] not in ('0', '0.0')
                and 'house' not in dd['mapfile'].lower()]   # las casas de jugador traen puntos de su interior
        if hijos:
            dd = zdb[hijos[0]]
            f['llegada_x'], f['llegada_y'], f['llegada_z'] = dd['revx'], dd['revy'], dd['revz']
            f['fuente_llegada'] = 'salida de la %d (base)' % hijos[0]

# región heredada de la madre para las que no están en el controlador
porz = {f['zona']: f for f in filas}
for f in filas:
    m = f['madre']
    hops = 0
    while not f['region'] and m != '' and m in porz and hops < 5:
        f['region'] = porz[m]['region']; m = porz[m]['madre']; hops += 1
    if not f['region']:
        f['region'] = 'Sin región'
    if not f['tipo']:
        f['tipo'] = 'Sin tipo'

# ---------- orden: el del XML ----------
ORD_TIPO = ['Home', 'Servicios', 'Zona', 'Ciudad', 'Instancia', 'Instancia Mundial', 'Instancia De Evento', 'PvP', 'Service', 'Casa de jugador', 'Otros', 'Sin tipo']
ORD_DIF = {'Difícil': 0, '': 1, 'Fácil': 2}
for f in filas:   # regiones que no están en el XML (heredadas o puestas a mano) van al final; «Sin región» la última
    if f['region'] != 'Sin región' and f['region'].lower() not in [r.lower() for r in regiones]:
        regiones.append(f['region'])
regiones.append('Sin región')
reg_low = [r.lower() for r in regiones]
FUERA = 10 ** 6
def raiz(f):
    """La primera zona madre (subiendo) que está en el XML; si ninguna está, None."""
    m, hops = f['madre'], 0
    while m != '' and hops < 6:
        if m in ctrl:
            return m
        m = porz[m]['madre'] if m in porz else ''
        hops += 1
    return None
def familia(f):
    # dificultades del mismo lugar juntas: mismo mapa o misma clave sin _EASY/_HARD
    return re.sub(r'_(EASY|HARD)$', '', f['clave'] or '') or f['mapa'] or str(f['zona'])
def tipo_n(f):
    return ORD_TIPO.index(f['tipo']) if f['tipo'] in ORD_TIPO else 50
for f in filas:
    z = f['zona']
    if z in ctrl:                                   # en su lugar del XML
        f['_k'] = (ctrl[z]['indice'], 0, 0, '', 0, z)
    elif raiz(f) is not None:                       # detrás de su zona madre del XML
        f['_k'] = (ctrl[raiz(f)]['indice'], 1, tipo_n(f), familia(f), ORD_DIF.get(f['dificultad'], 1), z)
    else:                                           # sin lugar en el XML: al final, por región y tipo
        r = f['region'].lower()
        f['_k'] = (FUERA + (reg_low.index(r) if r in reg_low else 99), 1, tipo_n(f), familia(f), ORD_DIF.get(f['dificultad'], 1), z)
filas.sort(key=lambda f: f['_k'])
for i, f in enumerate(filas, 1):
    f['orden'] = i
    del f['_k']

cols = ['orden', 'zona', 'nombre', 'propia', 'region', 'tipo', 'madre', 'dificultad', 'estado', 'mapa', 'privada', 'ini', 'controlador',
        'en_plugin', 'en_habilidad_gm', 'clave', 'clave_nombre', 'llegada_x', 'llegada_y', 'llegada_z', 'fuente_llegada',
        'puerta_zona', 'puerta_x', 'puerta_y', 'puerta_z']
with open(os.path.join(AQUI, 'zonas_maestra.csv'), 'w', encoding='utf-8-sig', newline='') as o:
    w = csv.DictWriter(o, fieldnames=cols, delimiter=';'); w.writeheader(); w.writerows(filas)

# ---------- resumen ----------
L = []
L.append('Zonas en la tabla: %d (sin contar %d ranuras vacías)' % (len(filas), sum(1 for r in cat.values() if r['categoria'] == '6_ranura_vacia')))
L.append('Por región: ' + ', '.join('%s %d' % kv for kv in collections.Counter(f['region'] for f in filas).most_common()))
L.append('Por tipo: ' + ', '.join('%s %d' % kv for kv in collections.Counter(f['tipo'] for f in filas).most_common()))
L.append('En el controlador: %d; en el plugin: %d; en la habilidad del GM: %d' % (
    sum(1 for f in filas if f['controlador']), sum(1 for f in filas if f['en_plugin']), sum(1 for f in filas if f['en_habilidad_gm'])))
L.append('Sin punto de llegada: %s' % ', '.join(str(f['zona']) for f in filas if not f['fuente_llegada']))
L.append('En el controlador pero no en el plugin: %s' % ', '.join(str(f['zona']) for f in filas if f['controlador'] and not f['en_plugin']))
L.append('En el plugin pero no en el controlador: %s' % ', '.join(str(f['zona']) for f in filas if f['en_plugin'] and not f['controlador']))
L.append('Región escrita distinto en el controlador: %s' % ', '.join(sorted({k['region'] for k in ctrl.values() if k['region'] not in regiones})))
open(os.path.join(AQUI, 'zonas_maestra_resumen.txt'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
print('\n'.join(L))
