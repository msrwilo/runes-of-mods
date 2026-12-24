"""Genera Resource/luascript/zz_runesofmods_zonas.lua desde zonas_maestra.csv.
Reemplaza TransferLove (la habilidad «Transporte de gatito» del GM: magia 500986 -> TransferCombo -> TransferLove, en 00538.lua)
sin tocar el original: este archivo se carga después (zz_) y redefine la función.
Menú: región -> Zonas | Instancias -> lugar, en el orden de la tabla maestra, con páginas de 12.
Idioma (23 dic 2026): el servidor no le pasa a Lua el idioma del jugador, asi que todo el menu va en claves de texto del juego
([ZONE_...], [C_NEXT_PAGE]...) que cada cliente traduce al suyo. Solo sirven claves que existan en el juego: una inventada sale vacia.
Lo que no tiene clave va en ingles y en ASCII.
"""
import csv, os, sys, unicodedata, collections
AQUI = os.path.dirname(os.path.abspath(__file__))
ROM = os.environ.get('ROM_CARPETA') or os.path.dirname(os.path.dirname(os.path.dirname(AQUI)))
DESTINO = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROM, 'Resource', 'luascript', 'zz_runesofmods_zonas.lua')
filas = list(csv.DictReader(open(os.path.join(AQUI, 'zonas_maestra.csv'), encoding='utf-8-sig'), delimiter=';'))

def num(s):
    try: return float(s)
    except: return None

def ascii(s):
    return unicodedata.normalize('NFKD', s).encode('ascii', 'ignore').decode('ascii')

def lua_str(s):
    return '"' + ascii(s).replace('\\', '\\\\').replace('"', '\\"') + '"'

# Textos propios -> claves del juego (comprobadas en eneu, es, ru y cn)
REGION = {'Candara': '[ZONE_YGGNO LAND]', 'Zandorya': '[ZONE_SAVILLEPLAINS]', 'Kolydia': '[ZONE_KOLYDIA]',
          'Otras': '[UI_WORLDMAP_OTHER]',
          'Archipielago De Shataem': 'Shataem Archipelago'}    # sin clave en el juego
GRUPO = {'Zonas': '[CHAT_MSG_ZONE]', 'Instancias': '[PB_DROPDOWN_INSTANCE]', 'PvP': 'PvP'}
NOMBRE = {'Residencia': '[ZONE_CUBE_1]'}

DIF = {'Difícil': '[INSTANCE_LEVEL_HARD]', 'Fácil': '[INSTANCE_LEVEL_EASY]', 'Normal': '[INSTANCE_LEVEL_NORMAL]'}
con_dif = collections.Counter((f['madre'], f['mapa']) for f in filas if f['dificultad'])

regiones, datos = [], {}
for f in filas:
    # 7 dic 2026 (Wilo): tambien Inicio, AtlasBG y Sin region, juntas en la region "Otras". Fuera solo casas de jugador.
    if f['tipo'] in ('Casa de jugador', 'Sin tipo'):
        continue
    region = 'Otras' if f['region'] in ('Inicio', 'AtlasBG', 'Sin región', '') else f['region']
    if f['clave_nombre'] and f['clave_nombre'] != 'ZONE_DEFAULT':
        texto = '[%s]' % f['clave_nombre']
    elif f['nombre'] and f['nombre'] != 'ZONE_DEFAULT':
        texto = NOMBRE.get(f['nombre'], f['nombre'])      # sin clave traducida: el nombre interno (p. ej. dgn_mirror_world01)
    else:
        continue
    dif = f['dificultad'] or ('Normal' if con_dif[(f['madre'], f['mapa'])] else '')
    if dif and not (f['clave_nombre'] or '').endswith(('_EASY', '_HARD')):
        texto += ' ' + DIF[dif]
    if f['fuente_llegada'] and num(f['llegada_x']) is not None:
        dest = (int(f['zona']), num(f['llegada_x']), num(f['llegada_y']), num(f['llegada_z']))
    elif f['puerta_zona'] and num(f['puerta_x']) is not None:
        dest = (int(f['puerta_zona']), num(f['puerta_x']), num(f['puerta_y']), num(f['puerta_z']))
        texto += ' >'      # va a la puerta, no adentro
    else:
        continue
    grupo = 'Zonas' if f['tipo'] in ('Zona', 'Ciudad', 'Home') else ('PvP' if f['tipo'] == 'PvP' else 'Instancias')
    texto = texto + '  (%s)' % f['zona']
    if region not in regiones:
        regiones.append(region); datos[region] = {'Zonas': [], 'Instancias': [], 'PvP': []}
    datos[region][grupo].append((texto, f['zona']) + dest)
if 'Otras' in regiones:
    regiones.remove('Otras'); regiones.append('Otras')

L = ['-- Generado por generar_habilidad_gm.py desde zonas_maestra.csv (Runes Of Mods). No editar a mano: se vuelve a generar.',
     '-- Reemplaza TransferLove de 00538.lua (habilidad del GM "Transporte de gatito"). El original no se toca.',
     '-- Un destino que termina en ">" lleva a la puerta de la instancia en el mundo, no adentro.',
     'RoM_ZonasGM = {']
for r in regiones:
    L.append('\t{ %s,' % lua_str(REGION.get(r, r)))
    for g in ('Zonas', 'Instancias', 'PvP'):
        L.append('\t\t{ %s,' % lua_str(GRUPO[g]))
        for texto, zona, zdest, x, y, z in datos[r][g]:
            L.append('\t\t\t{ %s, %d, %.1f, %.1f, %.1f },\t-- zona %s' % (lua_str(texto), zdest, x, y, z, zona))
        L.append('\t\t},')
    L.append('\t},')
L.append('}')
L.append(r'''
-- Lista con paginas (7 dic 2026). Devuelve el indice elegido (1..n), 0 si se cierra o se elige Salir, -1 si se elige Atras.
-- Al final de la lista: "Pagina siguiente" / "Pagina anterior" y luego "Atras" (niveles de abajo) o "Salir" (el primero).
function RoM_ZonasMenu( Player, titulo, opciones, con_atras )
	local POR_PAGINA = 12
	local pagina = 0
	while true do
		local ini = pagina * POR_PAGINA + 1
		local fin = math.min( ini + POR_PAGINA - 1, table.getn( opciones ) )
		local acc = {}
		DialogCreate( Player, EM_LuaDialogType_Select, titulo )
		for i = ini, fin do
			DialogSelectStr( Player, opciones[i] ); table.insert( acc, i )
		end
		if fin < table.getn( opciones ) then DialogSelectStr( Player, "[C_NEXT_PAGE] >>" ); table.insert( acc, "sig" ) end
		if pagina > 0 then DialogSelectStr( Player, "<< [SC_DANCEFES_SUKI_MAKE05]" ); table.insert( acc, "ant" ) end
		if con_atras then
			DialogSelectStr( Player, "<< [SO_110111_9]" ); table.insert( acc, "atras" )
		else
			DialogSelectStr( Player, "[SO_EXIT]" ); table.insert( acc, "salir" )
		end
		if DialogSendOpen( Player ) == false then return 0 end
		local n, r = 0, -2
		while true do
			Sleep( 1 ); n = n + 1
			r = DialogGetResult( Player )
			if r ~= -2 or n > 600 then break end
		end
		DialogClose( Player )
		if r == nil or r < 0 then return 0 end
		local a = acc[ r + 1 ]
		if a == nil or a == "salir" then return 0 end
		if a == "atras" then return -1 end
		if a == "sig" then pagina = pagina + 1
		elseif a == "ant" then pagina = pagina - 1
		else return a end
		Sleep( 3 )
	end
end

function TransferLove()
	local Player = OwnerID()
	if CheckBuff( Player, 501570 ) == true then
		ScriptMessage( Player, Player, 0, "[SC_WINDOW_OPENED]", 0 )
		return
	end
	AddBuff( Player, 501570, 0, -1 )
	local nombres = {}
	for i = 1, table.getn( RoM_ZonasGM ) do nombres[i] = RoM_ZonasGM[i][1] end
	while true do
		local ir = RoM_ZonasMenu( Player, "[BINDING_NAME_CHAT_ZONE]", nombres, false )
		if ir <= 0 then break end
		local region = RoM_ZonasGM[ir]
		local grupos, idx = {}, {}
		for g = 2, table.getn( region ) do
			if table.getn( region[g] ) > 1 then
				table.insert( grupos, region[g][1] ); table.insert( idx, g )
			end
		end
		local salir = false
		while true do
			local ig = RoM_ZonasMenu( Player, region[1], grupos, true )
			if ig == 0 then salir = true; break end
			if ig < 0 then break end
			local lista = region[ idx[ig] ]
			local textos = {}
			for i = 2, table.getn( lista ) do textos[i - 1] = lista[i][1] end
			local il = RoM_ZonasMenu( Player, region[1] .. " - " .. lista[1], textos, true )
			if il == 0 then salir = true; break end
			if il > 0 then
				local d = lista[il + 1]
				CancelBuff( Player, 501570 )
				ChangeZone( Player, d[2], 0, d[3], d[4], d[5], 0 )
				return
			end
		end
		if salir then break end
	end
	CancelBuff( Player, 501570 )
end
''')
open(DESTINO, 'w', encoding='ascii', newline=chr(10)).write(ascii(chr(10).join(L)))
tot = sum(len(v['Zonas']) + len(v['Instancias']) + len(v['PvP']) for v in datos.values())
print('regiones', len(regiones), '; destinos', tot, '->', DESTINO)
for r in regiones:
    print('  %-26s zonas %2d  instancias %2d  pvp %2d' % (r, len(datos[r]['Zonas']), len(datos[r]['Instancias']), len(datos[r]['PvP'])))
