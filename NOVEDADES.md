# Novedades de Runes Of Mods

## 0.18.0 (24 dic 2026)
- **Festivals:** turning one on or off now applies to every language file of the game (missing ones are taken from data.fdb). Before, only the Spanish file changed, so a server or client in another language could miss festival NPCs such as Donichuka.
- **Empty shop:** the original database has no shop items. A new button fills an empty shop with about 2,400 game items (backup first). New items are sold in every world, whatever the server's WorldID is.
- **GM teleport menu:** its texts now follow the language of each player's game.
- **Source notes (`parche` folder):** all the fixes made to the game since the last release (zones that open by themselves, black screen with DirectX 12, crash when changing zone, snow under roofs, Arcane Arena, memory, Game Master skills). The source differences now apply cleanly on the original release. Thanks to Drikkel for sharing Runes of Magic Dev.
- The game patch itself is not here: it is shared on the forum.
- Festividades en todos los idiomas, botón para llenar una tienda vacía, menú de teletransporte del GM en el idioma del jugador y notas de las correcciones del juego.

## 0.17.0 (23 dic 2026)
- **Any SQL Server instance:** the app detects the installed one (SQLEXPRESS, the default instance or any name); with more than one you choose it in Settings. The database installer does the same.
- **Translation:** the app starts in the Windows language (English if it is not es, en, ru or zh); messages, states, the updater and addon descriptions are translated; technical details in the log are now in English.
- **Source code:** four files were missing from the repository; it now builds from a clean copy.
- Correcciones del primer comentario del foro: cualquier instancia de SQL, traducción completa y código que compila solo.

## 0.16.2 — 10 dic 2026 (ningún disco ni carpeta por hecho)
- **La app ya no da por hecho que el juego está en una carpeta fija.** En una instalación nueva busca la carpeta del juego si el programa está dentro de ella; si no, la deja vacía y la preparación pide elegirla. Quien ya tenía sus ajustes no cambia. Pruebas: 233 de 233 bien.

## 0.16.1 — 10 dic 2026 (instalación sencilla)
- **Ya no hace falta crear un `compilar.bat` vacío** al instalar el zip de GitHub. Si el programa vive en una carpeta `app`, su carpeta madre es la raíz y ahí se guarda `datos\` (así la actualización automática nunca la toca). Una prueba nueva lo cubre.

## 0.16.0 — 9 dic 2026 (se actualiza sola desde GitHub, lista para publicar)
- **Actualización automática.** Al abrirse, la app pregunta a GitHub por el último release de `msrwilo/runes-of-mods`. Si trae una versión mayor y el archivo `RunesOfMods-app.zip`, aparece el botón «Actualizar a la versión X» junto al número de versión; al tocarlo baja el zip, cierra la app y la abre ya actualizada. Solo reemplaza la carpeta `app\`: ajustes, bitácora y respaldos (`datos\`) no se tocan. Sin internet o sin release, no pasa nada.
- **Para publicar:** README en español e inglés, licencia MIT, `docs\` con el mapa del código, cómo publicar y los pendientes, y `publicar.ps1` que corre las pruebas, arma el zip y crea el release.
- **Limpieza:** nombres personales fuera de los datos de ejemplo y de las pruebas, herramientas de desarrollo del navegador apagadas, y la lista de carpetas de copias de addons ya no trae rutas de una PC en particular.
- Pruebas: 232 en total, todas bien. La actualización se probó con un GitHub falso; falta probarla con un release real.

## Sin versión nueva — 7 dic 2026 (la píldora de la barra de título)
- **La píldora de estado de la barra de título ahora es el interruptor.** Apagado o con aviso: enciende todo (como «Encender sin jugar»). Listo o jugando: pide confirmar y apaga todo. Encendiendo: cancela. Ya no lleva a Inicio. Solo cambió interfaz\js\app.js; se ve al abrir la app otra vez. Sin probar.

## 0.15.1 — 6 dic 2026 (zonas en el orden del XML)
- **«Zonas» va en el orden en que están en `RAServerController.xml`.** Antes, dentro de cada grupo, iban por número. Ahora el XML, como lo acomodó Wilo, manda en todo: esta pestaña, la habilidad de teletransporte del GM y la lista del plugin de GM salen en ese mismo orden. Las listas del GM se ponen al día con `herramientas\zonas\actualizar_zonas.bat`, que también explica cómo agregar una zona (`herramientas\zonas\LEEME.md`). El XML no se toca.
- Sin ver la pantalla.

## 0.15.0 — 6 dic 2026 (pestaña «Personajes», zonas sin mapa, la tienda como la ve el juego, ventana de dificultad)
- **Tienda, igual que en el juego.** El servidor no manda a la tienda los artículos cuyo objeto no lleva la marca de tienda (bit `0x4` del `mode` del objeto, o `0x8` con precio gratis) ni los que no tienen precio; una categoría sin ningún artículo que pase no sale en el juego. Ahora la app usa la misma regla (sacada de `NetDC_DepartmentStoreChild.cpp` y de `ObjectStruct.h`): lo que no sale va **tachado y con un ojo cerrado**, y el detalle dice por qué. Así se explica que «Lotes y legendarios» (categoría 9) no aparezca: sus 29 artículos no tienen la marca. Medido en la base: de 2,651 vigentes, 2,482 salen en el juego (o no se puede saber: runas y llaves no traen `mode` en la base).
- **Arrastrar para cambiar de categoría:** arrastra una carta a una subcategoría de la izquierda; pide confirmar, respalda la base (`.bak`) y cambia solo las tres columnas de categoría.
- **Editar categorías:** con el lápiz del árbol: cambiar el nombre (Intro guarda, Esc cancela), volver al nombre de siempre, crear categorías y subcategorías nuevas (para luego arrastrar artículos ahí) y quitar las nuevas que sigan vacías. Los nombres se guardan en `datos\tienda-categorias-propias.json`, con copia previa. **El juego no cambia sus nombres:** los toma de sus propios textos (`SYS_ACCOUNTSTORE_TYPE_XX` en `string_XX.db`, dentro de `data.fdb`), que no se tocan.
- **Personajes (pestaña nueva):** todos los personajes por cuenta, con búsqueda, «Jugar con este» (el que arranca el juego), **Borrar** y **Recuperar**. Borrar hace lo mismo que el juego (marca el personaje como borrado; la fila sigue) y Recuperar lo regresa, si nadie más tomó su nombre. Las dos piden el servidor apagado y respaldan `ROM_World` antes. En Ajustes, el personaje ahora se elige en esta pestaña. Crear cuentas y personajes queda para el chat 5 del plan.
- **Zonas sin mapa:** en «Zonas», una lista con la etiqueta roja «Falta el mapa»: 17 zonas que tienen NPC pero ningún mapa (35 a 38, 181 a 189 y 254 a 257).
- **Idiomas del juego:** la lista sale ahora de `Resource\fdb\data.fdb`, porque `Resource\Data` se movió a la papelera.
- **Ruso y chino:** los nombres de las categorías de la tienda ya están traducidos; las descripciones de addons que no tienen traducción salen en inglés (antes en español). Traducción de IA, sin revisar.
- **Ventana de dificultad al entrar a una instancia.** Al tocar el portal de una mazmorra con modos sale la lista del propio juego (la misma de los NPC) con «Fácil», «Normal» y «Difícil», en el idioma del cliente, y **solo los modos que existen en tu servidor** (los que tienen su `Server\Zone_N.ini`). Con un solo modo se entra directo. En grupo, lo que elige el primero vale para los demás durante 30 minutos, para que nadie quede en otra copia de la mazmorra. Cerrar la lista sin elegir no hace nada (y hay 5 segundos de pausa antes de que vuelva a salir).
  - Cómo: Runes Of Mods escribe `Resource\luascript\zz_runesofmods_dificultad.lua` al encender el servidor (y al cambiar el ajuste). El servidor carga los scripts sueltos al final y en orden alfabético, así que este reemplaza `All_ZONE_BOSS_IN123` y `All_ZONE_BOSS_IN12` de `02437.lua`, que son las que usan los portales. Antes, el modo salía de un ajuste escondido (el del personaje o el del grupo). **No se compila el cliente** y no se toca ningún otro archivo del juego.
  - Mazmorras que pasan por ahí: 141 a 177 por tríos o pares, 178 a 189, 254 a 256 (y 33, 35 a 38 y 257, que tienen un solo modo). Las de antes de la 141 no tienen modos de este tipo y siguen igual. En este servidor faltan los `Zone_N.ini` de 163 a 180: esos modos no salen.
  - **Ajustes → Zonas:** «Elegir la dificultad al entrar a una instancia» (Sí por omisión). En No, el script se mueve a los respaldos (`datos\respaldos\lua`) y el juego vuelve a como era.
- Pruebas: 228 en total. Sin ver las pantallas nuevas, sin probar en el juego (tampoco la ventana de dificultad), y sin correr «Borrar» ni «Recuperar» contra la base real.

## 0.14.1 — 6 dic 2026 (zonas 1001 a 6001, idioma del servidor aparte, addons con agregar y quitar, filtro de moneda)
- **Ajustes de zona contaban mal.** Solo reconocían zonas de hasta 3 dígitos: las 7 zonas 1001, 1002, 2001, 3001, 4001, 5001 y 6001 no entraban en «todas las zonas del mundo (57)» ni se podían editar. Ahora son 64.
- **Idioma:** vuelven a ser dos. «Idioma y región del cliente» cambia Runes Of Mods y el juego (`RuneDev.ini`); «Idioma y región del servidor» cambia `Server\Global.ini` (`LanguageType`, `Datalanguage` y `Stringlanguage`) y puede ser distinto. Copia previa de cada archivo. Sin probar que el servidor arranque bien con un idioma que no sea `es`.
- **Addons:** botón «Agregar addon» (eliges su carpeta y se copia a `Resource\interface\addons`; pide que tenga un `.toc`), botón «Quitar» en cada addon (la carpeta se mueve a una papelera dentro de los respaldos, no se borra) y «Volver a leer». Los que dependen de otro salen debajo de él con «Parte de …» (wowmap-poi y WoWMapInstances bajo wowmap, RomBarrasLayout bajo adUI, aab_pydb bajo aaa_pylib). El aviso de atención solo sale en los que tienen nota: antes salía una caja vacía en todos.
- **Tienda:** el árbol de categorías ya no se aprieta cuando se despliega (los botones no se encogen y el texto largo baja de renglón); filtro por tipo de moneda (diamantes, bonificación, gratuita); el nombre de los artículos sale en el idioma de la pantalla (español, o inglés en los demás: la base solo trae esos dos) y el texto de ayuda de la búsqueda ya no dice «español o inglés».
- Pruebas: 212 en total, todas bien. Sin ver las pantallas ni probar en el juego.

## 0.14.0 — 6 dic 2026 (Tienda con nombres e imágenes, pestaña «Addons», un solo idioma)
- **Tienda:** las categorías llevan nombre (por ejemplo «Mejora de equipo › …») en vez de «categoría 1, 2, 3», y los artículos muestran su icono, leído de los `.dds` del juego (sin tocarlos). El juego solo trae nombre para los 12 grupos de arriba (en chino); los niveles de abajo los nombré yo por lo que contiene cada uno, **sin comparar con la tienda del juego**. Los objetos cuyo icono no está suelto en `Resource\interface\icons` llevan el icono general.
- **Addons (pestaña nueva):** los 26 addons del juego, qué hace cada uno, agrupados, con búsqueda y filtro. Prender o apagar cambia el nombre del `.toc` (`.toc.apagado`), no borra nada y deja copia en la carpeta de respaldos. Se nota al abrir el juego de nuevo. Avisa si apagas una librería que otros addons usan. Algunas descripciones (pbInfo, RuneCraft, d303Fix, GM_Config) son lo más probable, sin verificar.
- **Un solo idioma:** en Ajustes, «Idioma y región» cambia todo a la vez: Runes Of Mods, el cliente (`Resource\RuneDev.ini`, `Language=`) y el servidor (`Server\Global.ini`: `LanguageType`, `Datalanguage`, `Stringlanguage`). La región va dentro del nombre (English Europa / EE. UU., Español España / Latinoamérica). Runes Of Mods solo existe en español, inglés, ruso y chino: con otro idioma queda en inglés. El juego lo toma al abrirse y el servidor al encenderse. Copia previa de cada archivo; solo se tocan esos renglones. La opción de país del lanzador original está en `update.inf` (cifrado) y no se toca.
- Ruso y chino muestran en español los nombres de categorías y las descripciones de addons.
- Pruebas: 210 en total, todas bien. Sin ver las pantallas nuevas ni probar en el juego ni con el servidor.

## 0.13.1 — 5 dic 2026 (Festividades: por fecha de entrada y fechas editables)
- **Las festividades con fechas (Navidad, Año Nuevo y Día de Brujas) arrancan en «Por fecha».** Antes quedaban «Apagada» hasta que alguien las cambiaba, y por eso la Navidad no se encendió sola. Si ya habías elegido un modo, se respeta.
- **Cada festividad tiene botón «Cambiar fechas»** (o «Poner fechas» si no traía): desde y hasta, por día y mes; el año no cuenta y puede cruzar el fin de año. «Volver a las de siempre» regresa a las fechas originales. Con cualquier festividad puedes poner fechas propias y dejarla «Por fecha». Si ya estaba «Por fecha», se reajusta al reloj en el acto.
- **Sigue igual:** el servidor lee el archivo solo al arrancar; un cambio entra al apagar y volver a encender el servidor, y la pantalla lo avisa.
- Tu Navidad, que habías encendido a mano, quedó en «Por fecha».
- Pruebas: 200 en total, todas bien. Sin ver la pantalla nueva ni probar en el juego.

## 0.13.0 — 5 dic 2026 (pestaña «Zonas»: ajustes de cada zona)
- **Botón «Ajustes» en cada zona**, tanto en las abiertas como en la lista «Abrir otra zona». Abre una hoja con seis valores que el servidor lee de los `.ini`: **experiencia extra** (`ZoneValue_EXPBouns`), **puntos de talento extra** (`ZoneValue_TPBouns`), **botín extra** (`ZoneValue_TreasureBouns`), y las penalizaciones de muerte (**pérdida de experiencia**, **deuda de experiencia** y **deuda de puntos de talento**).
- **Alcance:** «Solo esta zona» escribe en su `Zone_N.ini`; «Todas las zonas del mundo / de mazmorras» escribe en `ZoneBase.ini` o `ZoneDungeon.ini`. Cada valor dice de dónde viene (propio, del tipo, de `Global.ini` o ningún archivo). «Usar el del tipo» quita el valor propio.
- **Seguro:** solo claves de una lista cerrada, con rango; copia previa de cada `.ini` en la carpeta de respaldos; nunca se borra (quitar = comentar con `;`); queda en la bitácora.
- **Lo que NO existe en los `.ini`:** velocidad de carrera y dificultad. El servidor no tiene esas claves, y la hoja lo dice. La velocidad del GM se maneja con los botones nuevos de GM-Addon_test (100 %, 150 %, 200 %, 300 %), sin probar en el juego.
- **Sin verificar:** que una zona ya abierta tome el cambio al cerrarla y volver a abrirla (el servidor lee los `.ini` al arrancar la zona; si no, hay que reiniciar el servidor); el significado exacto de las deudas de muerte; el aspecto de la hoja (no se vio en pantalla). Ruso y chino: traducción de IA, sin revisar.
- Pruebas: 197 en total, todas bien.

## 0.12.0 — 5 dic 2026 (pestañas «Tienda» y «Festividades»)
- **Nueva sección «Tienda».** Lista los artículos que se venden por diamantes (los vigentes y los quitados), con búsqueda por nombre o número. **Agregar** es en tres pasos: elegir el objeto (solo salen objetos que ya existen en la base), elegir categoría y precio, y confirmar. **Quitar** no borra nada: se le baja la vigencia y se puede **volver a poner**. Antes de cada cambio se guarda una copia de seguridad (`.bak`) de la base; si no se puede guardar, no se cambia nada. El juego debería mostrar el cambio en poco más de un minuto, sin reiniciar.
- **Nueva sección «Festividades».** Cada fiesta del juego se pone en **Apagada**, **Encendida** o **Por fecha**. Por fecha, con el reloj de la PC: Navidad (1 dic a 6 ene), Año Nuevo (26 dic a 7 ene) y Día de Brujas (20 oct a 2 nov). Esas fechas son una propuesta y se pueden cambiar en `datos\festividades.json`. Se edita solo el `;` de `disabletag_es.ini`, con copia previa. **El servidor lee ese archivo solo al arrancar:** después de un cambio hay que apagar y volver a encender el servidor, y la pantalla lo avisa. Cuando una fiesta cambia por fecha, sale un aviso en la bandeja.
- **Sin verificar:** que lo agregado se vea en el juego; el bit `DepartmentStore` del objeto (si no lo trae, el servidor lo descarta en silencio; por eso un objeto que nunca estuvo en la tienda lleva un aviso); que la zona lea el `.ini` suelto; que SQL Server pueda guardar el `.bak` en la carpeta definitiva. Ruso y chino: traducción de IA, sin revisar.
- Pruebas: 184 en total, todas bien. La parte de Windows (bandeja y escritura real) la confirma `compilar.bat` y el uso en vivo.

## 0.11.0 — 30 nov 2026 (paso 9, tanda C: todo el programa en cuatro idiomas)
- **Todas las pantallas y avisos están traducidos.** Inicio, Zonas, Preparación, las hojas de confirmación, los avisos de la bandeja, los mensajes de error, los nombres de clases y razas y los textos del programa (los que antes se escribían fijos en el código) ahora salen de `src\interfaz\idiomas\*.json`. Idiomas disponibles: **Español, English, Русский y 中文** (chino simplificado). Se elige en Ajustes → Idioma y cambia al instante, sin reiniciar.
  - Lo único que sigue en español es la **lista de novedades** (este archivo) y los **nombres de las zonas** (paso 11). Las frases de la **bitácora** se guardan en el idioma que estaba activo cuando se escribieron; los detalles técnicos de la bitácora (lo que se copia para pegar en el chat con Claude) siguen en español.
  - El texto de Ajustes → Idioma ya no dice que las demás pantallas siguen en español.
- **Ruso y chino:** la traducción la hizo una IA y **no la ha revisado una persona**. Los nombres de las clases y las razas están sin verificar contra el juego en ruso y chino. Si ves una frase rara, avisa y se corrige.
- **Fuentes:** la fuente de la aplicación (Atkinson Hyperlegible) no trae letras rusas ni chinas, así que en esos idiomas Windows pone **Segoe UI** (ruso) y **Microsoft YaHei** (chino). Es una decisión de diseño pendiente de revisar (`WIKI/guia-de-diseno.md`).
- Por dentro: `Textos.Actual` guarda el idioma elegido para todo el núcleo; los textos se piden con `Tx.T("clave", ("nombre", valor))` y las listas se unen con `Tx.Unir(...)` (cada idioma pone su «y»). Nada cambia en cómo funciona el programa.
- Pruebas: `TextosPruebas` ahora exige que **ru y zh estén completos** y con las mismas variables que el español, y hay dos pruebas nuevas (listas con la «y» de cada idioma y nombres de clase/raza por idioma). 140 en total; corrieron bien en la nube. La parte de Windows (bandeja, ventana, carpeta del juego) la confirma `compilar.bat`.
- Limitación conocida: la copia que se abre como administrador para dar el permiso (preparación) escribe sus frases en español.

## 0.10.0 — 23 nov 2026 (paso 9, segunda tanda: bandeja, salir, abrir con Windows y Conexiones)
- **Menú completo en el icono de la bandeja** (clic derecho): **Jugar**, **Encender sin jugar**, **Apagar todo**, **Abrir Runes Of Mods** y **Salir**. Solo se ven las que tocan al estado: con todo apagado, Jugar y Encender sin jugar; encendido, Jugar y Apagar todo; jugando o en «Revisar», Apagar todo. Sin la preparación terminada no aparecen Jugar ni Encender.
  - **Jugar y Encender sin jugar trabajan sin abrir la ventana.** El punto del icono cambia de color mientras enciende. Si algo falla con la ventana escondida, sale una notificación de Windows; al hacerle clic se abre Runes Of Mods en Inicio.
  - **Apagar todo no apaga directo:** abre la ventana en Inicio con la hoja de confirmación de siempre.
  - **Clic izquierdo** en el icono (y clic en cualquier notificación) abre la ventana **en Inicio**, como pide el flujo.
- **«Salir» con el servidor encendido pregunta antes.** Hoja «¿Apagar todo y salir?» con tres botones: **Apagar y salir** (rojo), **Salir y dejar encendido** y **Cancelar**. La hoja avisa que, con Runes Of Mods cerrado, las zonas ya no se abren solas al cruzar y el servidor no se apaga al cerrar el juego. «Apagar y salir» espera a que todo quede apagado y luego cierra; si algo no apaga, no cierra y lo dice. Con todo apagado, «Salir» cierra sin preguntar.
- **Abrir con Windows.** Nuevo ajuste en Ajustes → Windows: «Abrir Runes Of Mods al encender la PC» (Sí/No). Con Sí, Windows lo abre escondido en la bandeja (sin ventana y sin encender el juego). Se guarda en el registro de tu usuario (`HKCU\...\Run`, valor `RunesOfMods`), no pide permiso de administrador y también se ve en el Administrador de tareas → Aplicaciones de inicio. Si mueves la carpeta de Runes Of Mods, al abrirlo corrige la ruta solo. Si Windows no deja escribirlo, Ajustes no guarda y lo dice.
  - La primera vez (sin `ajustes.json`) se abre con ventana aunque venga de Windows, porque la preparación la necesita.
- **Doble clic en el .exe con Runes Of Mods ya abierto** trae al frente la ventana que ya estaba abierta (antes no pasaba nada).
- **Nueva sección «Conexiones».** Tarjetas con quién está dentro: personaje, cuenta, zona (con nombre) y desde cuándo («Desde las 20:17 (1 h 35 min)»). Tu cuenta va primero y lleva la marca **«Tú»**. Quien todavía está en la pantalla de personajes sale como «Eligiendo personaje». Se revisa cada 15 segundos. Sin nadie: **«Nadie conectado»**. Con el servidor apagado lo dice y no consulta la base.
  - «Desde» sale de la última entrada de la cuenta (`ROM_Account.PlayerAccount.LastLoginTime`, con precisión de minutos). Si la base no la tiene, o trae una hora en el futuro, se usa la hora en que Runes Of Mods vio entrar a esa persona y se marca «más o menos». Solo lectura; nunca se pide la columna de la contraseña.
- **Idiomas en un solo lugar.** Los textos pasaron de `src\interfaz\js\idiomas\*.js` a **`src\interfaz\idiomas\es.json` y `en.json`**. La ventana y el programa (menú de la bandeja, notificaciones) leen los mismos archivos. **Agregar un idioma es poner su archivo en esa carpeta**: aparece solo en Ajustes, con su nombre en su propio idioma. Cómo traducir: `TRADUCIR.md`. Ahora se traducen también Conexiones, la bandeja y sus notificaciones; Inicio, Zonas y Preparación siguen en español (tanda C).
  - La carpeta vieja `src\interfaz\js\idiomas\` ya no se usa: va a la papelera.
- Pruebas: 19 nuevas. `TextosPruebas` revisa los archivos de idioma de verdad: que sean válidos, que inglés tenga todas las claves y que ninguna traducción traiga claves que no existen o pierda un `{nombre}`. `ArranquePruebas` (abrir con Windows) y `ConexionesPruebas`. 138 en total; corrieron bien en la nube. La parte de Windows (bandeja, registro, arranque escondido) la confirma `compilar.bat`.

## 0.9.0 — 23 nov 2026 (paso 9, primera tanda: Bitácora, Ajustes completos e idioma)
- **Nueva sección «Bitácora».** Muestra todo lo que hizo Runes Of Mods, agrupado por día («Hoy», «Ayer» o la fecha) y con lo más reciente arriba. Cada renglón tiene la hora, un estado con icono y palabra (Bien, Atención, Error), la frase y, si aplica, el número de zona. Los errores llevan una raya roja a la izquierda y los avisos una ámbar.
  - Los renglones que guardan **detalle técnico** tienen una flecha: al pulsarlos se despliega el detalle y el botón **«Copiar detalle»**, que copia la hora, la acción, la frase y el detalle completo para pegarlo en el chat con Claude.
  - Arriba hay dos botones: **«Todo»** y **«Errores y avisos»**. El flujo pedía «solo errores»; también entran los avisos porque muchas veces el aviso es lo que explica el error.
  - Se ven los últimos 500 renglones del mes actual y del anterior.
- **Inicio: botón «Ver qué pasó».** Cuando algo falla (estado «Revisar»), junto a «Reintentar» aparece este botón: abre la Bitácora filtrada en errores y avisos, con el último ya desplegado.
- **Ajustes completos.** Antes solo tenía «Preparación». Ahora, en una sola columna:
  - **Personaje:** las tarjetas de tus personajes; pulsas una para elegirla. Necesita la base de datos encendida; si está apagada, lo dice.
  - **Al cerrar el juego:** «Apagar todo» (Sí/No) y **«Abrir Xpadder al jugar»** (Sí/No). Este último ya existía en `ajustes.json`, pero no se podía cambiar desde la app.
  - **Zonas:** «Cerrar las zonas vacías»: Nunca, a los 5, 10 o 30 minutos.
  - **Idioma:** Español o English (ver abajo).
  - **Carpetas:** la carpeta del juego, con «Elegir carpeta». Si la carpeta elegida no tiene el juego, no se acepta.
  - **Preparación:** igual que antes (permiso y «Deshacer preparación»).
  - **Acerca de:** la versión y el botón **«Novedades»**, que abre esta misma lista en una hoja.
  - Los cambios **no se guardan solos**: al cambiar algo aparece abajo la barra «Tienes cambios sin guardar» con **Descartar** y **Guardar**. Si intentas irte a otra sección con cambios pendientes, una hoja pregunta antes («Salir sin guardar» o «Cancelar»).
  - Al guardar, la bitácora anota qué cambió (por ejemplo «cerrar zonas vacías: 5 min»). Si no cambió nada, no escribe.
  - Los sí/no son selectores con «Sí» y «No», porque la guía de diseño todavía no tiene interruptor. La barra de cambios sin guardar es una pieza que hizo Claude y falta que el chat de la guía la confirme.
- **Idioma de la aplicación (pedido de Wilo, 23 nov 2026).** Nuevo ajuste con Español e English, guardado como `idioma` en `ajustes.json` (por omisión, español). **Por ahora solo cambian el menú, Bitácora, Ajustes, la hoja de Novedades y el botón «Ver qué pasó».** Inicio, Zonas, Preparación, los avisos y las notificaciones de Windows siguen en español hasta la tanda que los traduzca. Las frases de la bitácora se quedan en el idioma en que se escribieron, y esta lista de novedades está en español.
  - Cómo funciona: cada texto tiene una clave en `src\interfaz\js\idiomas\es.js` y `en.js`; si a un idioma le falta una clave, sale en español. Agregar otro idioma es copiar `en.js` y traducirlo.
- Iconos nuevos en el juego de iconos (Tabler 3.52.0, la misma versión): `language`, `news`, `device-gamepad-2` y `chevron-right`.
- Pruebas: 7 nuevas (`AjustesPantallaPruebas`): idioma, leer y guardar ajustes (solo cambia lo que llega; «preparado» y «abrir con Windows» no se tocan), rechazo de valores que no existen, bitácora y novedades. 119 en total; corrieron bien en la nube. La ventana (C# de Windows) solo cambió en una línea de `Program.cs` y la confirma `compilar.bat`.
- **Falta del paso 9 (siguiente tanda):** menú completo de la bandeja, «Salir» con hoja si el servidor está encendido, abrir con Windows, Conexiones y la traducción del resto de las pantallas.

## 0.8.0 — 23 nov 2026 (paso 8: el juego pide la zona y Runes Of Mods la abre)
- **Ya puedes cruzar a una zona apagada sin salir del juego.** Cuando tu personaje cruza a pie (o por un portal) hacia una zona que no está abierta, el servidor del juego deja un archivo `Server\ZoneRequest\<número>.txt` y espera hasta 3 minutos. Runes Of Mods mira esa carpeta cada segundo y, al ver el archivo, abre esa zona. La zona tarda unos 20 segundos en encender; cuando queda lista, el juego te pasa solo.
- **Avisos:** al empezar sale una notificación de Windows «Cambio de zona: Abriendo … para que cruces», aunque la ventana esté escondida. Cuando la zona queda lista: «Ya está abierta …. El juego te pasa solo.» Los mismos avisos salen en la pantalla Zonas si está abierta. Las zonas que abres a mano no sacan notificación de Windows, como antes.
- **Si no se puede abrir** (por ejemplo, hay menos de 1,024 MB de memoria libre), la notificación lo dice con la razón: «No se pudo abrir … para que cruces. No hay memoria para otra zona. Cierra una de las abiertas.» Si la zona empieza a abrir y falla: «… no encendió, así que no vas a poder cruzar.» Pasados los 3 minutos, el juego hace lo de siempre.
- Si la zona ya estaba abierta o abriéndose, no avisa: solo atiende el pedido.
- **Nada se borra.** Cada pedido atendido se mueve a `Server\ZoneRequest\atendidas\`, con el número de zona y la fecha y hora (`16-1123-090512.txt`). Los pedidos de más de 3 minutos (por ejemplo, los que quedaron con Runes Of Mods cerrado) ya no los espera nadie: se mueven como `16-viejo-…` sin abrir la zona. Un archivo que no es un pedido se aparta como `…-no-entendido-…`. Todo queda en la bitácora con la acción `zona.pedido`.
- El número del archivo puede traer canal (1016 = zona 16): se abre la zona `número % 1000`.
- Mientras se enciende o se apaga todo, el pedido espera a que termine (dentro de los 3 minutos).
- Pruebas: 10 nuevas (`PedidosZonaPruebas`). 112 en total (sin correr en la nube; las confirma `compilar.bat`).

## 0.7.2 — 22 nov 2026 (paso 7: grupos de zonas)
- **Las zonas ahora se muestran con los grupos de tu `RAServerController.xml`**, en dos niveles para que se vea qué es de qué:
  - **Región** (Inicio, Candara, Zandorya…): una barra de botones arriba, con «Todas» y cuántas zonas tiene cada una.
  - **Grupo** (Home, Zona, Instancia, Instancia Mundial, Instancia De Evento, Otros): solo aparece al elegir una región, con la leyenda «Grupos de Candara», sangrado bajo una línea que lo une a la región y como pestañas de texto con raya (más ligeras que la región). Así un grupo no se confunde con una región.
  - **Encabezados en las listas:** las tarjetas abiertas y la lista de «Abrir otra zona» se separan por secciones con título «Candara › Instancia» y cuántas zonas hay. Con una región elegida el título solo dice el grupo. Las tarjetas ya no repiten la región ni el grupo.
  - Los filtros valen para las tarjetas y para la lista; si dejan zonas abiertas fuera, la pantalla lo avisa («Hay 2 zonas abiertas fuera de este filtro»).
- **Orden:** el de tu archivo (región y grupo en el orden en que aparecen en el XML) y, dentro de cada grupo, por número de zona.
- «Servicios» (y «Service» de AtlasBG) no salen: son los servidores base, no zonas. Las zonas de AtlasBG (campos de batalla, grupo «PvP») tampoco, porque no son del mundo principal. Si quieres verlas en esta pantalla, dímelo.
- «kolydia» y «Kolydia» (así están escritas en el archivo) cuentan como la misma región.
- Un intento anterior de esta versión deducía el tipo por el nombre; se descartó. Su archivo `TipoZona.cs` quedó vacío (se puede borrar) y el original está en `papelera\TipoZona.cs.txt`.
- Pruebas: 1 nueva y 1 comprobación más en una existente. 102 en total (sin correr en la nube; las confirma `compilar.bat`).

## 0.7.1 — 22 nov 2026 (arreglo del paso 7)
- **Arreglo: la sección «Zonas» se quedaba en «Revisando las zonas…» y nunca cargaba.** Runes Of Mods solo atiende las órdenes de una lista cerrada (`Puente.cs`), y en la 0.7.0 no se agregaron las tres de zonas (`zonas.leer`, `zonas.abrir`, `zonas.cerrar`). La ventana las descartaba sin contestar y la pantalla se quedaba esperando.
- Prueba nueva que lee los archivos de la interfaz y revisa que toda orden que usan esté en esa lista. Con ella, este error habría fallado al compilar. 101 pruebas.

## 0.7.0 — 22 nov 2026 (paso 7 del plan: zonas)
- **Nueva sección «Zonas»** en el menú. Arriba, una tarjeta por cada zona abierta con su nombre, su número, cuántos jugadores tiene y cuánta memoria usa, y el botón **Cerrar**. A la derecha del título, la memoria que usan las zonas juntas y la que le queda libre a la PC. La pantalla se actualiza sola cada 3 segundos.
- **Abrir otra zona:** debajo de las tarjetas hay un buscador. Escribes parte del nombre o el número (no importan los acentos) y pulsas **Abrir** junto a la zona. Aparece su tarjeta con «Abriendo» y, cuando termina de cargar, un aviso «La zona … ya está abierta». Solo se puede abrir con el servidor encendido completo; con el servidor apagado la lista se ve, pero los botones quedan apagados y la pantalla dice que lo enciendas en Inicio.
- Si a la PC le quedan menos de 1,024 MB libres, no abre otra zona y lo dice: «No hay memoria para otra zona. Cierra una de las abiertas.» El límite es provisional hasta tener la medida real de cuánto usa cada zona (ver abajo).
- Si una zona no enciende, su tarjeta queda en rojo con «Falló», la frase de qué pasó y dos botones: **Reintentar** y **Quitar**.
- **Cerrar una zona a mano:** si no tiene jugadores, se cierra al pulsar. Si tiene gente, el botón es rojo y antes sale una hoja: «Hay 1 jugador en … Si la cierras, se desconecta.» La zona guarda y se cierra como al apagar todo.
- **Las zonas vacías se cierran solas** a los 10 minutos sin jugadores (el valor `minutosZonaVacia` de `datos\ajustes.json`; 0 = nunca; la pantalla de Ajustes para cambiarlo llega en el paso 9). La tarjeta dice «Se cierra en 7 min si sigue vacía». Si alguien entra, la cuenta se reinicia. Al cerrarla sale un aviso y queda en la bitácora.
- Reglas del cierre automático, decididas por Claude: **la última zona abierta nunca se cierra sola**, para que el servidor siempre tenga por dónde entrar; y una zona que todavía no dice cuántos jugadores tiene no cuenta como vacía. Los jugadores los cuenta el propio servidor cada 3 segundos (orden 1212).
- Inicio ahora dice «Encendido» aunque la zona de tu personaje esté cerrada, con tal de que haya otra zona abierta («Encendido. 2 zonas abiertas.»). Antes habría dicho «encendido a medias».
- **Para medir la memoria (V4):** un minuto después de que una zona queda lista, la bitácora anota cuánto usa («La zona … usa N MB») y cuánta memoria libre le queda a la PC. Al cerrar una zona también anota lo que usaba. Cada vez que cambia el número de jugadores de una zona, queda un renglón («Zona …: 1 jugador»); sirve para comprobar que el servidor los cuenta bien.
- **Arreglo del error 596 de la base de datos** («session is in the kill state»), que salió el 21 y el 22 de noviembre justo después de encender la base. Ahora, si la base da ese error u otro de conexión cortada, Runes Of Mods vacía sus conexiones viejas y repite la consulta hasta 3 veces, con 1 segundo entre una y otra. Si contesta, sigue como si nada; en la bitácora queda «La base de datos dio un error pasajero; se vuelve a intentar». Los demás errores no se repiten.
- Pruebas: 17 nuevas (14 de zonas y 3 del reintento). 100 en total.

## 0.6.1 — 22 nov 2026 (arreglo del paso 6)
- **«Jugar» ya abre el juego directo, sin XAMPP.** Antes Runes Of Mods abría `Client.exe` como un doble clic, y el juego primero abría su propio lanzador (`launcher.exe`). Ese lanzador busca actualizaciones en `http://127.0.0.1/Download/version.txt`, un archivo que solo existe si XAMPP está encendido. Sin XAMPP salía «Download http://127.0.0.1/Download/:0 version.txt fail!!» y el juego no abría.
- Ahora Runes Of Mods abre `Client.exe` con la indicación `NoCheckVersion` («no revises la versión»), desde la carpeta `Resource`. Es exactamente como lo abría el actualizador original del juego al terminar. Ya no aparece la ventana del lanzador y XAMPP puede quedarse apagado.
- No cambia ninguna pantalla. El juego sigue conectándose a tu servidor (127.0.0.1:21002), como antes.
- Pruebas: una nueva que revisa que el juego se abra con `NoCheckVersion`. 83 en total.

## 0.6.0 — 21 nov 2026 (paso 6 del plan: jugar y apagar)
- **«Jugar» ya funciona.** Enciende lo que falte (base de datos, servidor, zona de tu personaje) y al final abre el juego. En la lista de pasos aparece un cuarto: «Abrir el juego». Si el servidor ya estaba encendido, solo abre el juego. Si el juego ya estaba abierto, no abre otro.
- Si el ajuste «Abrir Xpadder» está en sí (así viene), también abre Xpadder, salvo que ya esté abierto. Al cerrar el juego lo cierra, pero solo si lo abrió Runes Of Mods.
- **Al cerrar el juego, el servidor se apaga solo**, después de una cuenta atrás de 30 segundos: en Inicio se ve «Apagando en 30 s.» con el botón **Dejar encendido**, y Windows muestra una notificación (clic en ella abre Runes Of Mods). Si vuelves a abrir el juego durante la cuenta, ya no se apaga.
- No se apaga solo cuando:
  - Alguien más sigue conectado. Se dice quién, por el nombre de su personaje: «Ana sigue en el juego. El servidor se queda encendido.»
  - El servidor se encendió con «Encender sin jugar» (modo anfitrión).
  - El ajuste «Apagar todo al cerrar el juego» está en No. Los dos ajustes ya existen en `datos\ajustes.json` (`apagarAlCerrarJuego` y `abrirXpadder`, ambos en sí); la pantalla de Ajustes para cambiarlos llega en el paso 9.
  - No se pudo revisar quién está conectado: por seguridad se queda encendido y lo avisa.
- Manda el último botón que pulsaste: después de «Jugar», cerrar el juego apaga; después de «Encender sin jugar», no.
- **La hoja «Apagar todo»** dice quién está jugando («Ana está jugando ahora. Si apagas, se desconecta.») y si el juego está abierto («El juego se va a cerrar.»). Al confirmar, primero le pide al juego que se cierre (como pulsar su X), espera hasta 15 segundos y luego apaga el servidor.
- Inicio dice «Jugando» cuando el juego está abierto, también si lo abriste por tu cuenta con el servidor encendido.
- Para saber si el juego está abierto se miran los programas del juego que corren desde la carpeta `Resource` (Client.exe y sus compañeros), no solo el que abrió Runes Of Mods. Así no importa si Client.exe abre otro programa y se cierra. Qué programas vio y con qué número queda en la bitácora («Procesos del juego: …»).
- Se quitó la sección «Muestra» del menú también en el código: ya no se cargaba bien sin el archivo que se movió a la papelera.
- Pruebas: 16 nuevas para jugar, la cuenta atrás, los invitados, «Dejar encendido» y el cierre del juego. 82 en total.

## 0.5.3 — 21 nov 2026
- **Si el servidor no acepta las órdenes, Runes Of Mods lo dice en unos 10 segundos** en vez de esperar tres minutos. Al conectarse, espera la primera respuesta de estado del servidor; si no llega, se detiene antes de mandar nada y en Inicio aparece «El servidor no acepta las órdenes de Runes Of Mods». En la bitácora queda dónde mirar: el registro del servidor (`Server\Controller\Log\<fecha>\Config.log`), que en ese caso dice «Key error packet id».
- Vale para «Encender sin jugar», «Probar la conexión» y «Apagar todo». Antes, «Apagar todo» habría esperado tres minutos y medio en ese mismo caso.
- No cambia ninguna pantalla.
- Pruebas: el servidor simulado de las pruebas ahora revisa la clave de cada orden y descarta las equivocadas, como el real. Hay una prueba con la clave buena y otra con la que causó el error de la 0.5.1. 66 pruebas.

## 0.5.2 — 21 nov 2026
- **Arreglo: el servidor ya debería aceptar las órdenes de Runes Of Mods.** En la 0.5.0 y la 0.5.1 el servidor las rechazaba todas (en su registro: «Key error packet id»), así que «Encender sin jugar» esperaba tres minutos y fallaba. La causa: cada orden lleva una clave fija de 8 números y Runes Of Mods mandaba la equivocada. El código fuente del juego trae dos copias del archivo donde están esas claves, con números distintos, y se había tomado la que no corresponde a este servidor. La clave buena se comprobó buscándola dentro de los programas instalados (el servidor y su Monitor traen la misma).
- No cambia ninguna pantalla. Solo cambia una línea del núcleo (`Servidor\NetBridge.cs`) y los ejemplos de sus pruebas.
- **Comprobado en la PC el 21 nov 2026 a las 21:22:** el servidor aceptó las órdenes y encendió los nueve servidores del mundo principal y la zona 17 (Bosque Norte De Janost). Su registro ya no dice «Key error».

## 0.5.1 — 21 nov 2026
- Se quitó la sección «Muestra» del menú. El archivo `src\interfaz\js\pantallas\muestra.js` queda sin uso; se puede mover a la papelera.
- Aviso: en la 0.5.0 el encendido no funciona todavía. «Probar la conexión» sí funciona, pero el servidor rechaza las órdenes de Runes Of Mods (en su registro: «Key error»). Se corrige en el siguiente chat.

## 0.5.0 — 21 nov 2026 (paso 5 del plan: encender)
- **«Encender sin jugar»** en Inicio. Enciende, en este orden y esperando a que cada parte esté lista:
  1. **La base de datos.** Si estaba apagada, la enciende y espera a que conteste.
  2. **El servidor del juego.** Enciende el servicio, se conecta con él y enciende los nueve servidores del mundo principal por grupos: Cuentas y Lista de servidores; Switch; Proxy; Master; Centro de jugadores y Centro de datos; Chat y Partición.
  3. **La zona de tu personaje**, con su nombre (por ejemplo «Zona de Heroe: Bosque Norte De Janost»). Cargar una zona puede tardar unos minutos.
  Cada paso se ve en una lista con su estado (en espera, en curso, listo, falló). La píldora de arriba y el punto del icono de la bandeja cambian con el estado: gris apagado, verde encendido, ámbar si hay que revisar algo.
- Lo que ya estaba encendido no se vuelve a encender. Runes Of Mods nunca le pide al servidor que encienda algo que no esté apagado o caído, porque el servidor abriría una segunda copia.
- **Antes de encender nada**, compara la lista de procesos que tiene el servidor con la del juego (`RAServerController.xml`). Si no coinciden, no enciende nada y lo dice: así nunca se equivoca de zona.
- **Cancelar** (mientras enciende): se detiene y apaga solo lo que encendió esa vez, incluida la base de datos si estaba apagada.
- **Apagar todo** (encendido o «Revisar»): pide confirmar y apaga zonas, servidores, el servicio del servidor y la base de datos, de arriba abajo. Cada servidor guarda antes de cerrarse. Es una versión sencilla: en la siguiente se agrega el apagado al cerrar el juego y el aviso si hay alguien conectado.
- Si algo falla, Inicio queda en «Revisar» con el paso que falló y una frase llana («La zona … no encendió. Puedes reintentar o apagar todo.»), y botones **Reintentar** y **Apagar todo**. El detalle técnico queda en la bitácora.
- Los nombres de las zonas se muestran en español: salen de la lista del servidor, que ya los traía. Si una zona no está ahí, se usa el nombre en inglés del juego.
- Solo se enciende el mundo principal (`Server\`). El segundo mundo de batallas (`ServerBG\`) no se toca al encender; «Apagar todo» sí lo apaga si estuviera encendido.
- Hay zonas que no se pueden encender por un error de la lista del servidor (por ejemplo la 109, que apunta al archivo de la 111). Si tu personaje está en una de esas, Runes Of Mods lo dice y pide elegir otro personaje.
- **Temporal, solo mientras se construye:** el recuadro «Probar la conexión» enciende los dos servicios si hace falta, se conecta con el servidor y compara las listas sin encender nada del juego. Se quita al terminar el lanzador.
- Si la base de datos está apagada, Inicio ya no marca error: dice que tu personaje se ve cuando la base esté encendida.
- «Jugar» todavía no abre el juego: llega en el paso 6.

## 0.4.0 — 21 nov 2026 (paso 4 del plan: permiso y servicios)
- **«Dar permiso» ya funciona** (paso 3 de la preparación). Al pulsarlo, Windows pide confirmación una sola vez y Runes Of Mods:
  1. Anota cómo estaban la base de datos y el servidor del juego (si arrancaban solos y quién podía manejarlos) en `datos\respaldos\servicios-AAAA-MM-DD.json`, y lo vuelve a leer para comprobar que quedó bien. Si no puede guardarlo, no cambia nada.
  2. Hace que los dos ya no arranquen solos con Windows.
  3. Te da permiso de encenderlos y apagarlos, solo a esos dos, sin pedir otra vez ser administrador.
  Si algo falla a medias, deja todo como estaba. Si dices que no en Windows, la preparación se queda en ese paso y lo explica.
- **Ajustes** tiene la sección «Preparación»: dice si hay permiso y cómo arranca cada uno de los dos. «Deshacer preparación» pide confirmar, deja los dos como estaban según el primer respaldo, quita el permiso y cierra Runes Of Mods. Los respaldos nunca se sobrescriben: cada preparación deja el suyo.
- Inicio deja de avisar «Falta dar el permiso» cuando el permiso ya está.
- Todavía no enciende ni apaga el juego: eso llega en el paso 5.

## 0.3.0 — 21 nov 2026 (paso 3 del plan: lectura de datos y ajustes)
- **Preparación de la primera vez.** Si Runes Of Mods no tiene ajustes guardados, abre una pantalla con cuatro pasos y el estado de cada uno (listo, ahora, pendiente, falló):
  1. **El juego**: revisa que en la carpeta estén el juego, el servidor, la lista de zonas y los datos. Si falta algo, «Elegir carpeta» abre el buscador de carpetas de Windows.
  2. **La base de datos**: se conecta y dice cuántos personajes encontró. Si no responde, lo explica y ofrece «Reintentar».
  3. **Permiso**: explica qué va a cambiar. El botón «Dar permiso» llega en la siguiente versión; mientras, se puede seguir sin él.
  4. **Tu personaje**: tarjetas con tus personajes (nombre, clase y nivel, zona donde quedó). Eliges uno y «Terminar».
- **Inicio** muestra el estado, la tarjeta del personaje elegido y «Cambiar personaje», que abre una hoja con todas las tarjetas. Mientras falte el permiso, un renglón lo avisa con «Terminar preparación». «Jugar» se ve pero todavía no enciende nada.
- Las zonas se muestran con su nombre del juego, en inglés (por ejemplo «Wailing Mountains»), y su número. La base de datos no trae los nombres en español.
- Los ajustes se guardan en `datos\ajustes.json`. Si ese archivo se daña, se aparta con otro nombre (no se borra) y se empieza de nuevo.
- Bitácora: cada cosa que hace la aplicación y cada error quedan en `datos\bitacora\`, un archivo por mes. Todavía no se ve en pantalla (llega en el paso 9).
- Runes Of Mods solo lee la base de datos del juego: cualquier consulta que no sea de lectura se rechaza antes de mandarse. La cuenta de cada personaje no se muestra en pantalla.

## 0.2.1 — 21 nov 2026 (correcciones del paso 2)
- La ventana vuelve a comportarse como una de Windows: tiene sombra, se acomoda al llevarla a una orilla de la pantalla, anima al minimizar y maximizar, y se puede agrandar o achicar desde cualquier orilla.
- Los botones de minimizar, maximizar y cerrar responden al instante al pasar el ratón, como los de Windows.

## 0.2.0 — 21 nov 2026 (paso 2 del plan: base de diseño)
- La ventana ya no usa el marco de Windows: tiene su propia barra arriba, con la franja de cinco colores de Tlaltícpac, el nombre, la píldora de estado y los botones de minimizar, maximizar y cerrar.
- Se mueve arrastrando la barra; doble clic en la barra la maximiza o la restaura. El tamaño se cambia desde las orillas, como cualquier ventana.
- Menú a la izquierda con Inicio, Zonas, Conexiones, Bitácora y Ajustes. Abajo, «Plegar menú» lo deja solo con iconos. Las secciones que aún no existen dicen en qué paso llegan.
- Letras Atkinson Hyperlegible Next y los iconos Tabler vienen dentro del programa: no se descarga nada de internet.
- Página «Muestra» con todas las piezas de la guía (botones, estados, campos, selector, tarjetas, hoja de confirmación y avisos) para revisar el diseño. Se quita al terminar el lanzador.
- Si Windows tiene las animaciones apagadas, el programa también las quita.

## 0.1.0 — 21 nov 2026 (paso 1 del plan: esqueleto)
- Primera versión. Abre una ventana vacía y pone un icono en la bandeja de Windows (un círculo claro con un punto gris).
- Clic izquierdo en el icono: abre la ventana. Clic derecho: «Abrir Runes Of Mods» y «Salir».
- La X de la ventana no cierra el programa: lo esconde en la bandeja. Para cerrarlo de verdad, «Salir» en el menú del icono.
- Solo puede haber una copia abierta a la vez.
- Todavía no enciende ni apaga nada.
