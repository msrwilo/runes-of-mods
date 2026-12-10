"""Genera interface/addons/GM-Addon_test/db/zones.lua (lista de teletransporte del plugin de GM) desde zonas_maestra.csv.
- Categorías = «Región - Zonas» / «Región - Instancias» / ..., en el orden de la tabla maestra (GM_A.zonas_orden).
- Cada zona que ya estaba conserva su bloque original tal cual (sus puntos y comentarios).
- Las que faltaban se agregan con su punto de llegada; las puertas de las instancias sin punto propio
  se agregan como punto dentro de su zona madre (así las pone también el original).
- La plantilla muestra cada lista de abajo hacia arriba, por eso las entradas se escriben en orden inverso.
Uso: python generar_plugin_gm.py [origen_zones.lua] [destino]
"""
import csv, os, re, sys, collections
AQUI = os.path.dirname(os.path.abspath(__file__))
ROM = os.environ.get('ROM_CARPETA') or os.path.dirname(os.path.dirname(os.path.dirname(AQUI)))
BASE = os.path.join(ROM, 'Resource', 'interface', 'addons', 'GM-Addon_test', 'db')
# el original del plugin (copia en fuentes); el de Resource ya es el generado
ORIGEN = sys.argv[1] if len(sys.argv) > 1 else os.path.join(AQUI, 'fuentes', 'zones-plugin-original.lua')
DESTINO = sys.argv[2] if len(sys.argv) > 2 else os.path.join(BASE, 'zones.lua')
filas = list(csv.DictReader(open(os.path.join(AQUI, 'zonas_maestra.csv'), encoding='utf-8-sig'), delimiter=';'))
t = open(ORIGEN, encoding='utf-8').read()
cuerpo = t.split('GM_A.zones = zones')[0]


def bloques_de_categoria(txt, ini):
    """Devuelve la lista de bloques {...} hijos de la tabla que abre en txt[ini] == '{'."""
    out, i, prof, inicio = [], ini + 1, 1, None
    while i < len(txt) and prof > 0:
        c = txt[i]
        if txt.startswith('--', i):
            j = txt.find('\n', i); i = len(txt) if j < 0 else j; continue
        if c in '"\'':
            j = i + 1
            while j < len(txt) and txt[j] != c:
                j += 2 if txt[j] == '\\' else 1
            i = j + 1; continue
        if c == '{':
            prof += 1
            if prof == 2: inicio = i
        elif c == '}':
            if prof == 2 and inicio is not None:
                out.append(txt[inicio:i + 1]); inicio = None
            prof -= 1
        i += 1
    return out

orig = {}   # zona -> texto del bloque
for m in re.finditer(r'(UI_[A-Z_]+)\s*=\s*\{', cuerpo):
    for b in bloques_de_categoria(cuerpo, m.end() - 1):
        mz = re.match(r'\{\s*(\d+)\s*,', b)
        if mz:
            orig.setdefault(int(mz.group(1)), b)
print('bloques originales:', len(orig))

def num(s):
    try: return float(s)
    except: return None

def lua_str(s):
    return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'

# puertas de instancias sin bloque propio -> se agregan a su zona madre
puertas = collections.defaultdict(list)
for f in filas:
    z = int(f['zona'])
    if z not in orig and not f['fuente_llegada'] and f['puerta_zona'] and num(f['puerta_x']) is not None \
            and f['tipo'] != 'Casa de jugador':
        # TEXT(clave) traduce una clave sola; con dificultad se usa el nombre en español
        nombre = f['clave_nombre'] if (f['clave_nombre'] and not f['dificultad']) else f['nombre']
        puertas[int(f['puerta_zona'])].append((nombre, f['puerta_x'], f['puerta_y'], f['puerta_z'], z))

def bloque_nuevo(f):
    z = int(f['zona'])
    clave = f['clave_nombre'] or f['nombre'] or ('Zona %d' % z)
    activa = 'false' if f['controlador'] == 'apagada' else 'true'
    puntos = []
    if f['fuente_llegada'] and num(f['llegada_x']) is not None:
        puntos.append('{ "Llegada", { %s, %s, %s }, },' % (f['llegada_x'], f['llegada_y'], f['llegada_z']))
    for nombre, x, y, zz, hija in puertas.get(z, []):
        puntos.append('{ %s, { %s, %s, %s }, },\t-- puerta de la %d' % (lua_str(nombre), x, y, zz, hija))
    if not puntos:
        return None
    return '{\t%d,\t%s,\t%s,\t{\n\t\t\t\t%s\n\t\t\t},\n\t\t}' % (z, activa, lua_str(clave), '\n\t\t\t\t'.join(puntos))

def agregar_puertas(b, z):
    """A un bloque original le agrega las puertas de instancias nuevas que salen a esa zona."""
    if not puertas.get(z):
        return b
    extra = ''.join('\t\t\t\t{ %s, { %s, %s, %s }, },\t-- puerta de la %d\n' % (lua_str(n), x, y, zz, h) for n, x, y, zz, h in puertas[z])
    # el último '}' del bloque cierra la entrada; el penúltimo cierra la lista de puntos
    cierre_lista = b.rstrip()[:-1].rstrip().rfind('}')
    return b[:cierre_lista] + extra + '\t\t\t' + b[cierre_lista:]

cats, orden = collections.OrderedDict(), []
sin_punto = []
for f in filas:
    z = int(f['zona'])
    tipo = f['tipo'] if f['tipo'] not in ('Zona', 'Ciudad', 'Home') else 'Zonas'
    if tipo == 'Instancia': tipo = 'Instancias'
    cat = '%s - %s' % (f['region'], tipo)
    if z in orig:
        b = agregar_puertas(orig[z], z)
    else:
        b = bloque_nuevo(f)
        if b is None:
            sin_punto.append(z); continue
    if cat not in cats:
        cats[cat] = []; orden.append(cat)
    cats[cat].append(b)

L = ['-- Generado por generar_plugin_gm.py desde zonas_maestra.csv (Runes Of Mods). No editar a mano: se vuelve a generar.',
     '-- Categorias por region y tipo en el orden de la tabla maestra. Los bloques de las zonas que ya estaban son los originales.',
     '-- La plantilla muestra la lista de abajo hacia arriba: por eso cada categoria va escrita al reves.',
     'local zones={']
for c in orden:
    L.append('\t[%s] = {' % lua_str(c))
    for b in reversed(cats[c]):
        L.append('\t\t' + b + ',')
    L.append('\t},')
L.append('}')
L.append('GM_A.zones = zones')
L.append('GM_A.zonas_orden = { ' + ', '.join(lua_str(c) for c in orden) + ' }')
open(DESTINO, 'w', encoding='utf-8', newline='\n').write('\n'.join(L) + '\n')
print('categorias', len(orden), '; zonas', sum(len(v) for v in cats.values()), '; sin punto (no van):', sin_punto)
print('puertas agregadas a su zona madre:', {k: len(v) for k, v in puertas.items()})
for c in orden: print('  %-40s %d' % (c, len(cats[c])))
