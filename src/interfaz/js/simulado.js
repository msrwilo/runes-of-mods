// Datos de muestra para ver las pantallas en un navegador, sin el programa.
// Dentro de Runes Of Mods nunca se usan.
const esperar = (ms) => new Promise((r) => setTimeout(r, ms));
const parametros = new URLSearchParams(location.search);
const sinBase = parametros.has("sinbase");
let permiso = parametros.has("conpermiso");
let ajustes = parametros.has("preparado") || permiso
  ? { preparado: permiso, personajeDBID: 1, carpetaJuego: "E:\\Games\\ROM" }
  : null;

const PERSONAJES = [
  { dbid: 1, nombre: "Heroe", nivel: 62, nivelSub: 40, clase: "Explorador", claseSub: "Mago", zona: 17, zonaNombre: "Zona de ejemplo", esGM: true, ultimaSalida: "2026-03-28T17:51:22" },
  { dbid: 2, nombre: "Ejemplo", nivel: 1, nivelSub: 0, clase: "Guardián", claseSub: null, zona: 1, zonaNombre: "Wailing Mountains", esGM: false, ultimaSalida: "2021-05-21T09:47:48" },
];

// Servidor de muestra: recorre los pasos del encendido y avisa como lo haría el programa.
let servidor = { estado: parametros.has("encendido") ? "listo" : "apagado", pasos: [], frase: null, operando: false, cuenta: null };
let cancelado = false;
let dejado = false;
function progreso(emitir, cambio) {
  servidor = { ...servidor, ...cambio };
  emitir({ orden: "servidor.progreso", ...servidor });
}
async function encenderMuestra(emitir) {
  cancelado = false;
  const pasos = [
    { clave: "base", titulo: "Base de datos", estado: "espera" },
    { clave: "servidor", titulo: "Servidor del juego", estado: "espera" },
    { clave: "zona", titulo: "Zona de Heroe: Bosque Norte De Janost", estado: "espera" },
  ];
  const marcar = (i, estado, detalle) => { pasos[i] = { ...pasos[i], estado, detalle }; progreso(emitir, { pasos: [...pasos] }); };
  progreso(emitir, { estado: "encendiendo", pasos, frase: "Encendiendo…", operando: true });
  const etapas = [
    [0, "Encendiendo…", 900], [1, "Cuentas y Lista Servidores (1 de 9)", 700], [1, "Master (5 de 9)", 700], [1, "Chat y Particion (8 de 9)", 700], [2, "Cargando la zona… puede tardar unos minutos.", 1500],
  ];
  for (const [i, detalle, ms] of etapas) {
    if (i > 0 && pasos[i - 1].estado !== "listo") marcar(i - 1, "listo");
    marcar(i, "curso", detalle);
    await esperar(ms);
    if (cancelado) { progreso(emitir, { estado: "apagando", pasos: [], frase: "Cancelando: apagando lo que se encendió…" }); await esperar(800); return progreso(emitir, { estado: "apagado", frase: "Se canceló. Quedó apagado lo que se había encendido.", operando: false }); }
  }
  if (parametros.has("falla")) { marcar(2, "fallo", "La zona Bosque Norte De Janost no encendió. Puedes reintentar o apagar todo."); return progreso(emitir, { estado: "aviso", frase: "La zona Bosque Norte De Janost no encendió. Puedes reintentar o apagar todo.", operando: false }); }
  marcar(2, "listo");
  progreso(emitir, { estado: "listo", frase: "Encendido. Ya puedes abrir el juego y entrar en Bosque Norte De Janost.", operando: false });
}

// Tienda y Festividades de muestra (M6 y M7)
const TIENDA_CATEGORIAS = [[1, 1, -1], [3, 1, 1], [3, 2, 1], [8, 2, 2]];
const NOMBRES_GRUPO = { 1: "Pociones y consumibles", 3: "Certificados", 8: "Monturas" };
const NOMBRES_SUB = { "1.1": "Pociones de experiencia", "3.1": "Caza", "3.2": "Mazmorras", "8.2": "Monturas de 30 días" };
const nombresCat = (c) => {
  const grupo = NOMBRES_GRUPO[c[0]], sub = c[1] >= 0 ? NOMBRES_SUB[`${c[0]}.${c[1]}`] : null;
  return { grupo, sub, hoja: null, ruta: [grupo, sub].filter(Boolean).join(" › ") };
};
const tiendaCategorias = () => TIENDA_CATEGORIAS.map((c) => ({
  categoria: c, ...nombresCat(c),
  cuantos: tiendaVigentes.filter((a) => a.categoria.join() === c.join()).length,
  quitados: tiendaQuitados.filter((a) => a.categoria.join() === c.join()).length,
}));
const tiendaPropias = new Map();
let tiendaVigentes = [
  { guid: 1, objeto: 203574, nombre: "Poción de experiencia de alta calidad", categoria: [1, 1, -1], diamantes: 0, bonificacion: 280, gratis: 0 },
  { guid: 2, objeto: 201618, nombre: "Poción de habilidad de maestro", categoria: [1, 1, -1], diamantes: 0, bonificacion: 140, gratis: 0 },
  { guid: 3, objeto: 202819, nombre: "Certificado de caza de mamuts", categoria: [3, 1, 1], diamantes: 12, bonificacion: 0, gratis: 0 },
  { guid: 2327, objeto: 206200, nombre: "Montura Mamut con coraza de madera (30 días)", categoria: [8, 2, 2], diamantes: 75, bonificacion: 0, gratis: 0 },
];
let tiendaQuitados = [];
const ADDONS_MUESTRA = [
  { carpeta: "Xpadder", titulo: "Xpadder", que: "Permite jugar con un mando.", grupo: "mando", estado: "encendido", autor: "—" },
  { carpeta: "MiMapa", titulo: "Mi mapa", que: "Mapa propio de Wilo.", grupo: "mapa", estado: "apagado", autor: "Wilo" },
  { carpeta: "MiMapaPoi", titulo: "Mi mapa POI", que: "Puntos de interés del mapa.", grupo: "mapa", padre: "MiMapa", estado: "encendido" },
  { carpeta: "LibMath", titulo: "LibMath", que: "Librería de cálculo que usan otros addons.", grupo: "lib", estado: "encendido", usadoPor: "Mi mapa", aviso: "Si la apagas, otros addons dejan de andar." },
];
const TIENDA_OBJETOS = [
  { id: 206200, nombre: "Montura Mamut con coraza de madera (30 días)", yaSeVende: true, sugerido: { categoria: [8, 2, 2], diamantes: 75, bonificacion: 0, gratis: 0 } },
  { id: 206201, nombre: "Montura Mamut con coraza de madera (7 días)", yaSeVende: true, sugerido: { categoria: [8, 1, 2], diamantes: 28, bonificacion: 0, gratis: 0 } },
  { id: 202819, nombre: "Certificado de caza de mamuts", yaSeVende: false, sugerido: null },
];
// Valores que la vista previa recuerda mientras no se recargue la página.
const ajustesZona = { base: { botin: 5 }, mazmorra: {}, propios: {} };
let festiPendiente = false;
const V = (d, h) => ({ desde: d, hasta: h });
const FESTIVIDADES = [
  { etiqueta: 2, modo: "fecha", encendida: true, coincide: true, porFechaDisponible: true, ventana: V([12, 1], [1, 6]), dentroDeLaVentana: true },
  { etiqueta: 3, modo: "apagada", encendida: false, coincide: true, porFechaDisponible: true, ventana: V([12, 26], [1, 7]), dentroDeLaVentana: false },
  { etiqueta: 12, modo: "encendida", encendida: false, coincide: false, porFechaDisponible: true, ventana: V([10, 20], [11, 2]), dentroDeLaVentana: false },
  ...[4, 5, 6, 7, 9, 10, 11, 13, 60].map((n) => ({ etiqueta: n, modo: "apagada", encendida: false, coincide: true, porFechaDisponible: false, ventana: null, dentroDeLaVentana: false })),
].map((f) => ({ fechasPropias: false, fechasDeCajon: f.ventana, ...f }));

// Zonas de muestra (paso 7). ?sinzonas: servidor apagado. Región y grupo como en RAServerController.xml; el orden es el de aparición.
const R = (region, grupo, ordenGrupo) => ({ region, grupo, ordenGrupo });
const HOME = R("Inicio", "Home", 0), CAMPO_C = R("Candara", "Zona", 1), INST_C = R("Candara", "Instancia", 2), MUND_C = R("Candara", "Instancia Mundial", 3);
const CAMPO_Z = R("Zandorya", "Zona", 4), INST_Z = R("Zandorya", "Instancia", 5), CAMPO_G = R("Gerador", "Zona", 6);
const ZONAS = [
  { numero: 1, nombre: "Montañas Aulladoras", ...HOME }, { numero: 400, nombre: "Residencia", ...HOME }, { numero: 401, nombre: "Castillo De Gremio", ...HOME },
  { numero: 2, nombre: "Fuente Plateada", ...CAMPO_C }, { numero: 3, nombre: "Costa Cuervo", ...CAMPO_C }, { numero: 4, nombre: "Valle De Aslan", ...CAMPO_C },
  { numero: 100, nombre: "Tutorial", ...INST_C }, { numero: 101, nombre: "Caverna De Pruebas", ...INST_C }, { numero: 102, nombre: "Abadía Abandonada", ...INST_C },
  { numero: 201, nombre: "Galería Sangrienta", ...MUND_C }, { numero: 205, nombre: "Corredor De La Resurección (Ystra)", ...MUND_C },
  { numero: 15, nombre: "Colinas Del Trueno", ...CAMPO_Z }, { numero: 16, nombre: "Bosque Sur De Janost", ...CAMPO_Z }, { numero: 17, nombre: "Bosque Norte De Janost", ...CAMPO_Z },
  { numero: 127, nombre: "Mazmorras De Dalanis", ...INST_Z }, { numero: 129, nombre: "Arena De Warnorken", ...INST_Z },
  { numero: 27, nombre: "Estuario De Las Lamentaciones", ...CAMPO_G }, { numero: 28, nombre: "Jungla De Hortek", ...CAMPO_G },
];
// Abiertas en desorden a propósito: la pantalla las ordena como el archivo (región y grupo) y luego por número.
let abiertas = [
  { numero: 17, nombre: "Bosque Norte De Janost", ...CAMPO_Z, estado: "abierta", jugadores: 1, megas: 1184, cierraEn: null, frase: null },
  { numero: 101, nombre: "Caverna De Pruebas", ...INST_C, estado: "abierta", jugadores: 0, megas: 640, cierraEn: 4, frase: null },
  { numero: 2, nombre: "Fuente Plateada", ...CAMPO_C, estado: "abierta", jugadores: 0, megas: 906, cierraEn: 7, frase: null },
  { numero: 1, nombre: "Montañas Aulladoras", ...HOME, estado: "abierta", jugadores: 2, megas: 760, cierraEn: null, frase: null },
];
if (parametros.has("fallo")) abiertas.push({ numero: 4, nombre: "Valle De Aslan", ...CAMPO_C, estado: "fallo", jugadores: null, megas: null, cierraEn: null, frase: "La zona Valle De Aslan no encendió. Puedes entrar al juego en otra zona o reintentar." });

// Ajustes y bitácora de muestra (paso 9)
let ajustesMuestra = { carpetaJuego: "E:\\Games\\ROM", personajeDBID: 1, apagarAlCerrarJuego: true, minutosZonaVacia: 10, abrirXpadder: true, abrirConWindows: false, ventanaDificultad: true, idioma: parametros.get("idioma") ?? "es", idiomaJuego: "eneu", idiomaServidor: "es", idiomasJuego: [{ codigo: "eneu", nombre: "English (Europa)", app: "en" }, { codigo: "enus", nombre: "English (EE. UU.)", app: "en" }, { codigo: "es", nombre: "Español (España)", app: "es" }, { codigo: "saes", nombre: "Español (Latinoamérica)", app: "es" }] };
const ahora = new Date();
// Hora local sin zona, como la escribe la bitácora real
const hace = (min) => { const d = new Date(ahora.getTime() - min * 60000 - ahora.getTimezoneOffset() * 60000); return d.toISOString().slice(0, 19); };
const BITACORA = [
  { hora: hace(2), nivel: "info", accion: "zona.pedido", frase: "Ya está abierta Bosque Sur De Janost. El juego te pasa solo.", zona: 16 },
  { hora: hace(3), nivel: "info", accion: "zona.pedido", frase: "Abriendo Bosque Sur De Janost para que cruces.", zona: 16 },
  { hora: hace(40), nivel: "error", accion: "zona.abrir", frase: "La zona Valle De Aslan no encendió. Puedes entrar al juego en otra zona o reintentar.", detalle: "ControlServidor.AbrirZonaAsync: el controlador contestó estado 0 tras 180 s\nzona=4 index=12 pid=null\nRAServerController: ZONE_4 [Valle De Aslan] sin respuesta", zona: 4 },
  { hora: hace(41), nivel: "aviso", accion: "memoria", frase: "Quedan 1,300 MB libres: después de esta zona ya no cabe otra." },
  { hora: hace(60 * 26), nivel: "info", accion: "ajustes.guardar", frase: "Se guardaron los ajustes (2 cambios).", detalle: "cerrar zonas vacías: 5 min\nidioma: en" },
  { hora: hace(60 * 26 + 5), nivel: "info", accion: "app.abrir", frase: "Se abrió Runes Of Mods 0.8.0." },
  { hora: hace(60 * 50), nivel: "info", accion: "servidor.apagar", frase: "Se apagó todo." },
];

export async function simular({ orden, datos }, emitir = () => {}) {
  await esperar(orden === "preparacion.baseDeDatos" || orden === "personajes.leer" ? 700 : 80);
  switch (orden) {
    case "hola": return { orden, nombre: "Runes Of Mods", version: "vista previa" };
    case "app.estado":
      return { orden, hayAjustes: Boolean(ajustes), preparado: ajustes?.preparado ?? false, carpetaJuego: "E:\\Games\\ROM", personajeDBID: ajustes?.personajeDBID ?? null, permisoDisponible: false, idioma: ajustesMuestra.idioma, idiomas: [{ valor: "es", texto: "Español" }, { valor: "en", texto: "English" }] };
    case "preparacion.revisarCarpeta":
    case "preparacion.elegirCarpeta": {
      const ok = !String(datos ?? "").includes("ROMM");
      return { orden: "preparacion.revisarCarpeta", carpeta: datos ?? "E:\\Games\\ROM", completa: ok, piezas: [
        { clave: "juego", nombre: "El juego", ruta: "Resource\\Client.exe", encontrada: ok },
        { clave: "servidor", nombre: "El servidor del juego", ruta: "Server\\Controller\\RAServerController.exe", encontrada: true },
        { clave: "lista", nombre: "La lista de zonas del servidor", ruta: "Server\\Controller\\RAServerController.xml", encontrada: true },
        { clave: "datos", nombre: "Los datos del juego", ruta: "Resource\\fdb\\data.fdb", encontrada: ok },
      ] };
    }
    case "preparacion.baseDeDatos":
      return sinBase ? { orden, ok: false, frase: "La base de datos no está encendida.", apagada: true } : { orden, ok: true, personajes: PERSONAJES.length };
    case "personajes.leer":
      return sinBase ? { orden, ok: false, frase: "La base de datos no está encendida.", apagada: true }
        : { orden, ok: true, elegido: ajustes?.personajeDBID ?? null, personajes: PERSONAJES };
    case "preparacion.guardar":
      ajustes = { preparado: permiso, personajeDBID: datos?.personajeDBID ?? ajustes?.personajeDBID, carpetaJuego: datos?.carpeta };
      return { orden, ok: true };
    case "personaje.elegir":
      if (ajustes) ajustes.personajeDBID = datos;
      return { orden, ok: true, personajeDBID: datos };
    case "permiso.estado":
      return { orden, disponible: true, tienePermiso: permiso, preparado: permiso, hayRespaldo: permiso, servicios: [
        { nombre: "La base de datos", inicio: permiso ? "solo arranca cuando se enciende" : "arranca solo con Windows", manual: permiso },
        { nombre: "El servidor del juego", inicio: permiso ? "solo arranca cuando se enciende" : "arranca solo con Windows", manual: permiso },
      ] };
    case "permiso.dar":
      await esperar(1200);
      if (parametros.has("cancelar")) return { orden, ok: false, cancelado: true, frase: "No se dio el permiso. Sin él, Runes Of Mods no puede encender ni apagar el juego." };
      permiso = true; if (ajustes) ajustes.preparado = true;
      return { orden, ok: true, cancelado: false, frase: "Listo. Runes Of Mods ya puede encender y apagar el juego." };
    case "permiso.deshacer":
      permiso = false; if (ajustes) ajustes.preparado = false;
      return { orden, ok: true, cancelado: false, frase: "Listo. Tu equipo quedó como estaba antes de la preparación." };
    case "servidor.estado": return { orden, ...servidor };
    case "servidor.encender": encenderMuestra(emitir); return { orden, ok: true };
    case "servidor.jugar":
      (async () => {
        await encenderMuestra(emitir);
        if (servidor.estado !== "listo") return;
        progreso(emitir, { estado: "jugando", frase: "Jugando en Bosque Norte De Janost. Al cerrar el juego, el servidor se apaga solo." });
        if (!parametros.has("cerrar")) return;
        await esperar(2500);   // ?cerrar: el juego se cierra y empieza la cuenta atrás
        dejado = false;
        for (let s = 30; s > 0; s--) { if (dejado) return; progreso(emitir, { estado: "listo", pasos: [], cuenta: s, frase: `Apagando en ${s} s.` }); await esperar(1000); }
        if (dejado) return;
        progreso(emitir, { estado: "apagando", cuenta: null, frase: "Apagando todo…", operando: true }); await esperar(1500);
        progreso(emitir, { estado: "apagado", frase: "Todo apagado.", operando: false });
      })();
      return { orden, ok: true };
    case "servidor.dejarEncendido":
      dejado = true;
      progreso(emitir, { estado: "listo", cuenta: null, frase: "Se queda encendido. Apágalo con «Apagar todo» cuando termines." });
      return { orden, ok: true };
    case "servidor.antesDeApagar":
      return { orden, juegoAbierto: servidor.estado === "jugando", invitados: parametros.has("invitado") ? ["Ana"] : [], seSabe: true };
    case "servidor.cancelar": cancelado = true; return { orden, ok: true };
    case "servidor.apagar":
      (async () => { progreso(emitir, { estado: "apagando", pasos: [], frase: "Apagando todo…", operando: true }); await esperar(1500); progreso(emitir, { estado: "apagado", frase: "Todo apagado.", operando: false }); })();
      return { orden, ok: true };
    case "zonas.leer": {
      const apagado = parametros.has("sinzonas");
      return { orden, servidor: apagado ? "apagado" : "encendido", frase: apagado ? "El servidor está apagado. Enciéndelo en Inicio para abrir zonas." : null,
        minutosVacia: 10, megasLibres: 9210, megasZonas: apagado ? null : abiertas.reduce((t, z) => t + (z.megas ?? 0), 0),
        abiertas: apagado ? [] : abiertas, todas: ZONAS };
    }
    case "personajes.lista": {
      const f = (dbid, nombre, cuenta, nivel, esGM = false) => ({ dbid, nombre, cuenta, nivel, nivelSub: 0, clase: "Sacerdote", claseSub: null, raza: "Humano", zona: 2, zonaNombre: "Fuente Plateada", esGM, ultimaSalida: "2026-12-06T07:00:00" });
      if (!globalThis.__personajes) globalThis.__personajes = { vigentes: [f(1, "Heroe", "cuenta1", 100, true), f(2, "Heroe2", "cuenta2", 1), f(10, "Saco", "cuenta12", 1)], borrados: [f(13, "Viejo", "cuenta12", 5)] };
      return { orden, ok: true, elegido: ajustesMuestra.personajeDBID, servidorEncendido: false, ...globalThis.__personajes };
    }
    case "personaje.borrar":
    case "personaje.recuperar": {
      const P = globalThis.__personajes, borrar = orden === "personaje.borrar";
      const [de, a] = borrar ? [P.vigentes, P.borrados] : [P.borrados, P.vigentes];
      const i = de.findIndex((x) => x.dbid === datos.dbid);
      if (i >= 0) a.push(de.splice(i, 1)[0]);
      return { orden, ok: true, frase: borrar ? `${datos.nombre} quedó borrado. Se recupera desde «Borrados».` : `${datos.nombre} volvió a su cuenta.` };
    }
    case "zonas.sinMapa":
      return { orden, ok: true, vacias: 728, zonas: [{ numero: 35, nombre: "Zona 35", npcs: 732 }, { numero: 38, nombre: "Zona 38", npcs: 648 }, { numero: 181, nombre: "Zona 181", npcs: 213 }] };
    case "zonas.abrir": {
      const z = ZONAS.find((x) => x.numero === datos);
      abiertas = abiertas.filter((x) => x.numero !== datos).concat({ ...z, estado: "abriendo", jugadores: null, megas: null, cierraEn: null, frase: null });
      setTimeout(() => { abiertas = abiertas.map((x) => x.numero === datos ? { ...x, estado: "abierta", jugadores: 0, megas: 870, cierraEn: 10 } : x); emitir({ orden: "zonas.aviso", tipo: "exito", frase: `La zona ${z.nombre} ya está abierta.` }); }, 4000);
      return { orden, ok: true, frase: `Abriendo la zona ${z.nombre}… puede tardar unos minutos.` };
    }
    case "zonas.cerrar": {
      const z = abiertas.find((x) => x.numero === datos.numero);
      if (z?.jugadores > 0 && !datos.confirmado) return { orden, ok: false, pideConfirmar: true, frase: `Hay 1 jugador en ${z.nombre}. Si la cierras, se desconecta.` };
      abiertas = abiertas.map((x) => x.numero === datos.numero ? { ...x, estado: "cerrando" } : x);
      setTimeout(() => { abiertas = abiertas.filter((x) => x.numero !== datos.numero); }, 2500);
      return { orden, ok: true, frase: `Cerrando la zona ${z?.nombre}…` };
    }
    // Ajustes de zona (5 dic 2026): vista previa con una zona del mundo y una mazmorra
    case "zonas.ajustes.leer": {
      const z = ZONAS.find((x) => x.numero === datos.numero);
      if (!z) return { orden, ok: false, frase: "No encuentro el archivo de esa zona en el servidor." };
      const mazmorra = /Instancia/.test(z.grupo ?? "");
      const base = ajustesZona[mazmorra ? "mazmorra" : "base"];
      const propio = ajustesZona.propios[z.numero] ?? {};
      const CLAVES = [["exp", "ZoneValue_EXPBouns", 10000], ["tp", "ZoneValue_TPBouns", 10000], ["botin", "ZoneValue_TreasureBouns", 10000],
        ["muerteExp", "DeadExpDownRate", 100], ["deudaExp", "DeadDebtExpRate", 100], ["deudaTp", "DeadDebtTpRate", 100]];
      return { orden, ok: true, numero: z.numero, tipo: mazmorra ? "mazmorra" : "base", archivoTipo: mazmorra ? "ZoneDungeon.ini" : "ZoneBase.ini",
        zonasDelTipo: mazmorra ? 96 : 62, servidorEncendido: !parametros.has("sinzonas"),
        valores: CLAVES.map(([id, clave, max]) => {
          const p = propio[id] ?? null, d = base[id] ?? null;
          return { id, clave, max, efectivo: p ?? d ?? 0, origen: p != null ? "zona" : d != null ? "tipo" : "defecto", propio: p, delTipo: d, propiasEnElTipo: id === "exp" ? 1 : 0 };
        }) };
    }
    case "zonas.ajustes.guardar": {
      const z = ZONAS.find((x) => x.numero === datos.numero);
      const mazmorra = /Instancia/.test(z?.grupo ?? "");
      for (const [id, valor] of Object.entries(datos.valores)) {
        if (datos.alcance === "tipo") { if (valor != null) ajustesZona[mazmorra ? "mazmorra" : "base"][id] = valor; }
        else { ajustesZona.propios[datos.numero] ??= {}; if (valor == null) delete ajustesZona.propios[datos.numero][id]; else ajustesZona.propios[datos.numero][id] = valor; }
      }
      return { orden, ok: true, cambio: true, frase: "Listo. Una zona ya abierta lo toma al cerrarla y volver a abrirla." };
    }
    // Paso 9
    case "ajustes.leer":
      return { orden, version: "vista previa", ...ajustesMuestra };
    case "ajustes.guardar":
      ajustesMuestra = { ...ajustesMuestra, ...datos };
      return { orden, ok: true, cambios: Object.keys(datos).length };
    case "bitacora.leer":
      return { orden, eventos: parametros.has("bitacoravacia") ? [] : BITACORA };
    case "conexiones.leer": {
      // ?conexiones=apagado | nadie | (cualquier otro: dos personas)
      const modo = parametros.get("conexiones");
      if (modo === "apagado") return { orden, ok: true, encendido: false, conexiones: [] };
      if (modo === "nadie") return { orden, ok: true, encendido: true, conexiones: [] };
      const local = (min) => { const d = new Date(Date.now() - min * 60000); return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 19); };
      return { orden, ok: true, encendido: true, conexiones: [
        { cuenta: "wilo", personaje: "Heroe", zona: 17, zonaNombre: "Bosque Norte De Janost", desde: local(95), aproximado: false, tuya: true },
        { cuenta: "ana", personaje: "Anita", zona: 2, zonaNombre: "Varanas", desde: local(12), aproximado: true, tuya: false },
        { cuenta: "beto", personaje: null, zona: null, zonaNombre: null, desde: local(1), aproximado: false, tuya: false },
      ] };
    }
    // Tienda (M6): ?tienda=apagada | vacia | (cualquier otro: 3 artículos de muestra)
    case "tienda.leer": {
      const modo = parametros.get("tienda");
      if (modo === "apagada") return { orden, ok: false, apagada: true, frase: "La base de datos no está encendida." };
      const texto = (datos?.texto ?? "").toLowerCase();
      const todos = datos?.quitados ? tiendaQuitados : tiendaVigentes;
      const filtro = datos?.categoria ?? [];
      const lista = modo === "vacia" ? [] : todos.filter((a) => (!texto || a.nombre.toLowerCase().includes(texto) || String(a.objeto) === texto) && filtro.every((n, i) => a.categoria[i] === n) && (!datos?.moneda || (datos.moneda === 1 ? a.diamantes > 0 : datos.moneda === 2 ? a.bonificacion > 0 : a.gratis > 0)));
      return { orden, ok: true, quitados: !!datos?.quitados, total: lista.length, articulos: lista.slice(datos?.desde ?? 0, (datos?.desde ?? 0) + (datos?.cuantos ?? 50)).map((a) => ({ ...a, oculto: a.categoria[0] === 9 ? 1 : 0, ruta: nombresCat(a.categoria).ruta })), categorias: tiendaCategorias().map((c) => ({ ...c, enJuego: c.categoria[0] === 9 ? 0 : c.cuantos })), propias: [...tiendaPropias].map(([clave, nombre]) => ({ clave, nombre })) };
    }
    case "tienda.iconos":
      return { orden, ok: true, iconos: {} };
    case "addons.leer":
      if (parametros.get("addons") === "error") return { orden, ok: false, frase: "No se pudo leer la carpeta de addons." };
      return { orden, ok: true, juegoAbierto: false, addons: ADDONS_MUESTRA.map((a) => ({ ...a })) };
    case "addons.agregar":
      ADDONS_MUESTRA.push({ carpeta: "Nuevo", titulo: "Nuevo", que: "Addon agregado de prueba.", grupo: "otros", estado: "encendido" });
      return { orden, ok: true, frase: "Se agregó Nuevo. El juego lo carga al abrirse de nuevo." };
    case "addons.quitar": {
      const i = ADDONS_MUESTRA.findIndex((x) => x.carpeta === datos.carpeta);
      if (i >= 0) ADDONS_MUESTRA.splice(i, 1);
      return { orden, ok: true, frase: `Se quitó ${datos.carpeta}. Su carpeta quedó en la papelera de respaldos.` };
    }
    case "addons.cambiar": {
      const a = ADDONS_MUESTRA.find((x) => x.carpeta === datos.carpeta);
      if (a) a.estado = datos.encendido ? "encendido" : "apagado";
      return { orden, ok: true, frase: `Listo. ${datos.carpeta} quedó ${datos.encendido ? "encendido" : "apagado"}. Se nota al abrir el juego de nuevo.` };
    }
    case "tienda.buscarObjeto": {
      const q = String(datos?.texto ?? "").toLowerCase();
      const objetos = TIENDA_OBJETOS.filter((o) => String(o.id) === q || o.nombre.toLowerCase().includes(q));
      return { orden, ok: true, objetos };
    }
    case "tienda.agregar":
      await esperar(500);
      tiendaVigentes.push({ guid: 2652 + tiendaVigentes.length, objeto: datos.objeto, nombre: TIENDA_OBJETOS.find((o) => o.id === datos.objeto)?.nombre ?? `#${datos.objeto}`, categoria: datos.categoria, diamantes: datos.diamantes, bonificacion: datos.bonificacion, gratis: datos.gratis });
      return { orden, ok: true, frase: "Listo. Ya se vende en la tienda. El juego lo muestra en poco más de un minuto.", guid: 2652 };
    case "tienda.mover": {
      const a = tiendaVigentes.find((x) => x.guid === datos.guid);
      if (!a) return { orden, ok: false, frase: "Solo se cambian de categoría los artículos vigentes." };
      a.categoria = datos.categoria;
      return { orden, ok: true, frase: `«${a.nombre}» quedó en ${datos.categoria.join(".")}.`, guid: a.guid };
    }
    case "tienda.nombrarCategoria":
      if (datos.nombre?.trim()) tiendaPropias.set(datos.clave, datos.nombre.trim()); else tiendaPropias.delete(datos.clave);
      return { orden, ok: true, clave: datos.clave, frase: datos.nombre?.trim() ? `Listo: «${datos.nombre.trim()}».` : "La categoría volvió a como estaba." };
    case "tienda.cambiarPrecio": {
      const a = tiendaVigentes.find((x) => x.guid === datos.guid);
      if (!a) return { orden, ok: false, frase: "Ese artículo está quitado o ya no existe: primero hay que volver a ponerlo." };
      await esperar(300);
      Object.assign(a, { diamantes: datos.diamantes, bonificacion: datos.bonificacion, gratis: datos.gratis });
      return { orden, ok: true, frase: "Listo. Tiene su precio nuevo. El juego lo muestra en poco más de un minuto.", guid: a.guid };
    }
    case "tienda.quitar": {
      const i = tiendaVigentes.findIndex((a) => a.guid === datos.guid);
      if (i >= 0) tiendaQuitados.push(...tiendaVigentes.splice(i, 1));
      return { orden, ok: true, frase: "Quitado de la tienda. No se borró: se puede volver a poner." };
    }
    case "tienda.restaurar": {
      const i = tiendaQuitados.findIndex((a) => a.guid === datos.guid);
      if (i >= 0) tiendaVigentes.push(...tiendaQuitados.splice(i, 1));
      return { orden, ok: true, frase: "Vuelve a venderse en la tienda." };
    }
    // Festividades (M7): ?festi=sinarchivo | (cualquier otro: las doce)
    case "festividades.leer": {
      if (parametros.get("festi") === "sinarchivo") return { orden, ok: true, hayArchivo: false, archivo: "E:\Games\ROM\Resource\Data\disabletag_es.ini", festividades: [] };
      return { orden, ok: true, hayArchivo: true, archivo: "E:\Games\ROM\Resource\Data\disabletag_es.ini", pendienteReinicio: festiPendiente, servidorEncendido: servidor.estado !== "apagado", festividades: FESTIVIDADES.map((f) => ({ ...f })) };
    }
    case "festividades.guardar": {
      const f = FESTIVIDADES.find((x) => x.etiqueta === datos.etiqueta);
      if (!f) return { orden, ok: false, frase: "Esa festividad no existe." };
      f.modo = datos.modo;
      f.encendida = f.modo === "encendida" || (f.modo === "fecha" && f.dentroDeLaVentana);
      f.coincide = true;
      festiPendiente = servidor.estado !== "apagado";
      return { orden, ok: true, cambio: true, frase: festiPendiente ? "Listo. Entra al apagar y volver a encender el servidor." : "Listo. Entra la próxima vez que enciendas el servidor." };
    }
    case "festividades.fechas": {
      const f = FESTIVIDADES.find((x) => x.etiqueta === datos.etiqueta);
      if (!f) return { orden, ok: false, frase: "Esa festividad no existe." };
      if (datos.restablecer) { f.ventana = f.fechasDeCajon ?? null; f.fechasPropias = false; if (!f.ventana) { f.porFechaDisponible = false; if (f.modo === "fecha") f.modo = "apagada"; } }
      else {
        const ok = (m, d) => m >= 1 && m <= 12 && d >= 1 && d <= new Date(2024, m, 0).getDate();
        if (!ok(datos.mesDesde, datos.diaDesde) || !ok(datos.mesHasta, datos.diaHasta)) return { orden, ok: false, frase: "Esas fechas no existen. Revisa el día y el mes." };
        f.ventana = V([datos.mesDesde, datos.diaDesde], [datos.mesHasta, datos.diaHasta]); f.fechasPropias = true; f.porFechaDisponible = true;
      }
      return { orden, ok: true, cambio: false, frase: "Listo. Fechas guardadas." };
    }
    case "app.novedades":
      return { orden, ok: true, version: "vista previa", texto: "# Novedades de Runes Of Mods\n\n## 0.9.0 — 23 nov 2026\n- **Nueva sección Bitácora.** Todo lo que hizo la app, por día.\n- Ajustes completos con barra de `cambios sin guardar`.\n  - Personaje, apagado, zonas, idioma y carpeta.\n\n## 0.8.0 — 23 nov 2026\n- El juego pide la zona y Runes Of Mods la abre.\n" };
    case "servidor.probar":
      await esperar(900);
      return parametros.has("difiere")
        ? { orden, ok: false, frase: "La conexión funciona, pero la lista del servidor no coincide con la del juego. No se encenderá nada hasta revisarlo.", enXml: 172, enControlador: 171, diferencias: ["El controlador tiene 171 procesos y el XML 172.", "#84: el XML dice «ZONE_17 [Bosque Norte De Janost]» y el controlador «ZONE_18 [Otra]»."], masDiferencias: 0, zona: 17, zonaNombre: "Bosque Norte De Janost", indexZona: 84, encendieron: [] }
        : { orden, ok: true, frase: "La conexión funciona y la lista del servidor coincide con la del juego. Ya se puede encender.", enXml: 172, enControlador: 172, diferencias: [], masDiferencias: 0, zona: 17, zonaNombre: "Bosque Norte De Janost", indexZona: 84, encendieron: ["La base de datos", "El servidor del juego"] };
    default: return { orden };
  }
}
