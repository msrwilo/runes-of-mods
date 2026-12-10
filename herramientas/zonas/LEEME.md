# Zonas: orden y cómo agregar una

## La regla

**El orden de las zonas lo da `Server\Controller\RAServerController.xml`.** Ese orden lo siguen:

- la pestaña «Zonas» de Runes Of Mods, que lee el XML directo;
- la habilidad de teletransporte del GM («Transporte de gatito»), en `Resource\luascript\zz_runesofmods_zonas.lua`;
- la lista de teletransporte del plugin de GM, en `Resource\interface\addons\GM-Addon_test\db\zones.lua`.

Las dos listas del GM se generan desde aquí con `actualizar_zonas.bat`. Las herramientas no escriben en el XML.

Cómo queda el orden:

1. Cada zona del XML va en el lugar que tiene en el XML.
2. Una instancia que no está en el XML (solo existe en la base) va justo después de su zona madre. La zona madre es la de `revzoneid` en `ZoneObjectDB`, adonde se sale de la instancia. Si son varias, van por tipo y con sus dificultades juntas: Difícil, Normal, Fácil.
3. Lo que no tiene ningún lugar en el XML va al final, por región.
4. En las listas del GM, cada región se parte en «Zonas» e «Instancias» (el plugin usa «Región - Tipo»). Dentro de cada parte se respeta el mismo orden.
5. No entran a la habilidad del GM las regiones Inicio y AtlasBG, las casas de jugador ni las zonas sin región o sin tipo.

## Cómo agregar una zona

1. **La base** (`ObjectData`, tabla `ZoneObjectDB`). La zona N es la fila con `guid = 750000 + N`. Lo más seguro es copiar la fila de una zona parecida y cambiar:
   - `mapfile` y `mapname1`: su mapa;
   - `revzoneid`, `revx`, `revy` y `revz`: dónde se revive. En una instancia, `revzoneid` es la zona adonde se sale, y eso la pone detrás de esa zona en las listas.
   - Antes de escribir en la base, saca un respaldo.
2. **El archivo de la zona:** `Server\Zone_N.INI`, igual que los demás:
   ```
   [BOOT]
   ZoneID		= N
   BaseIni 	= .\ZoneBase.ini
   ```
3. **El controlador:** en `Server\Controller\RAServerController.xml`, copia el bloque `<Class Type="ServerXML">` de una zona y pégalo **en el lugar donde quieres que salga**. Ese lugar es su orden en todas las listas. Cambia:
   - `RegionName`: la región, escrita igual que las otras de esa región.
   - `GroupName`: el tipo, por ejemplo Zona, Instancia, Instancia Mundial, Instancia De Evento o PvP.
   - `ServerName`: `ZONE_N [Nombre en español]`.
   - `CmdLine`: `Zone_N.INI`.
   - Hazlo con el servidor apagado. El controlador y Runes Of Mods ubican cada proceso por su posición en el archivo.
4. **El nombre que ve el jugador:** la clave `ZONE_<mapname1>` en los textos del juego (`string_XX.db` dentro de `Resource\fdb\data.fdb`). Si no existe, las listas usan el nombre que pusiste entre corchetes en el XML.
5. **Correr `actualizar_zonas.bat`** con SQL Server prendido. La habilidad del GM entra al prender el servidor o con `/gm ? reloadplot`. El plugin entra al recargar la interfaz del juego.
6. **Si la zona no sale en las listas del GM**, es porque no tiene punto de llegada. Ponlo en `zonas_propias.csv` y vuelve a correr el `.bat`.

## `zonas_propias.csv` (opcional)

Sirve para lo que el juego no trae. Usa `;` como separador, con una fila por zona y la primera fila de títulos:

| Columna | Para qué |
|---|---|
| `zona` | Número de zona. Obligatorio. |
| `llegada_x`, `llegada_y`, `llegada_z` | Dónde aparece el GM al ir a esa zona. Se ve con la posición del personaje en el juego. |
| `nombre` | Nombre que sale si no hay clave de texto. |
| `clave_nombre` | Clave de texto del juego para el nombre (por ejemplo `ZONE_MI_MAPA`). |
| `madre`, `dificultad` | Para una instancia que no está en el XML: detrás de qué zona va, y si es Difícil o Fácil. |
| `region`, `tipo` | Solo para zonas que no están en el XML. En las del XML mandan las del XML. |
| `puerta_zona`, `puerta_x`, `puerta_y`, `puerta_z` | La puerta en el mundo de una instancia, para ir a la entrada en vez de adentro. |
| `nota` | Libre. |

Una celda vacía no cambia nada.

## Qué hay en esta carpeta

- `actualizar_zonas.bat`: corre los tres pasos en orden y se detiene si uno falla.
- `armar_maestra.py`: arma `zonas_maestra.csv`, con el orden y todos los datos de cada zona, y `zonas_maestra_resumen.txt`, que dice qué zonas no tienen punto de llegada y cuáles faltan en el plugin. Solo lee.
- `generar_habilidad_gm.py`: escribe `zz_runesofmods_zonas.lua`. Este archivo redefine `TransferLove` de `00538.lua` sin tocar el original, porque el servidor carga los scripts en orden alfabético y `zz_` va al último. Muestra un menú de región, luego Zonas o Instancias, luego el lugar, en páginas de 12. Un destino que termina en «>» lleva a la puerta de la instancia.
- `generar_plugin_gm.py`: escribe `zones.lua` del plugin. Los puntos de las zonas que el plugin ya traía se copian tal cual desde `fuentes\zones-plugin-original.lua`.
- `fuentes\`: el `zones.lua` original del plugin, el `00538.lua` original y el catálogo de zonas.
- `lib\`: lectura de `data.fdb`.

Necesita Python 3, `sqlcmd` y SQL Server (`.\SQLEXPRESS`; se puede cambiar con la variable `ROM_SQL`). La carpeta del juego se deduce de dónde está esta carpeta (`<juego>\RunesOfMods\herramientas\zonas`); se puede cambiar con `ROM_CARPETA`.
