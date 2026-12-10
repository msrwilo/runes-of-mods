// Idioma de la ventana (paso 9, pedido de Wilo del 23 nov 2026).
//
// Los textos viven en interfaz/idiomas/<código>.json, uno por idioma. Los mismos archivos los lee
// el C# (Nucleo/Textos.cs) para el menú de la bandeja y las notificaciones de Windows.
// Cada texto tiene una clave; si falta en el idioma elegido, se usa el español (es.json).
// Para agregar un idioma basta con poner su archivo en esa carpeta: ver TRADUCIR.md.
// Todas las pantallas pasan por aquí (tanda C). Las frases de la bitácora y las novedades se quedan en el idioma en que se escribieron.

let actual = "es";
let base = {};      // es.json: siempre cargado, es el respaldo de cualquier clave
let elegido = {};   // el idioma elegido (es el mismo objeto que base si es español)
let disponibles = [{ valor: "es", texto: "Español" }];
const oyentes = [];

export const idioma = () => actual;

/** Idiomas que hay en la carpeta (los manda el C# en app.estado), para el campo de Ajustes. */
export const idiomasDisponibles = () => disponibles;
export function ponerDisponibles(lista) {
  if (Array.isArray(lista) && lista.length) disponibles = lista;
}

async function leer(id) {
  try {
    const r = await fetch(`idiomas/${id}.json`, { cache: "no-store" });
    return r.ok ? await r.json() : null;
  } catch {
    return null;
  }
}

/** Carga el idioma (y el español como respaldo) y repinta. Si el archivo no existe, se queda en español. */
export async function ponerIdioma(id) {
  if (!Object.keys(base).length) base = (await leer("es")) ?? {};
  const nuevo = id && id !== "es" ? await leer(id) : null;
  const sigue = nuevo ? id : "es";
  elegido = nuevo ?? base;
  const cambio = sigue !== actual;
  actual = sigue;
  document.documentElement.lang = actual;
  if (cambio) for (const f of oyentes) f(actual);
}

export function alCambiarIdioma(f) { oyentes.push(f); }

/** Texto de la clave. {nombre} se cambia por vars.nombre. Si no existe en ningún idioma, devuelve la clave. */
export function t(clave, vars = {}) {
  const texto = elegido[clave] ?? base[clave] ?? clave;
  return texto.replace(/\{(\w+)\}/g, (_, k) => String(vars[k] ?? ""));
}

/** Formato regional de fecha y hora del idioma elegido (es-MX para español). */
const region = () => (actual === "es" ? "es-MX" : actual);

/** Número con separadores del idioma elegido (1,234 / 1 234 / 1.234). */
export function numero(n) {
  return Number(n).toLocaleString(region());
}

/** Lista en lenguaje natural: «a, b y c» (cada idioma pone su coma y su «y»). */
export function unir(lista) {
  if (lista.length <= 1) return lista[0] ?? "";
  return t("comun.listaY", { lista: lista.slice(0, -1).join(t("comun.coma")), ultimo: lista[lista.length - 1] });
}

export function fecha(d, opciones) {
  return d.toLocaleDateString(region(), opciones);
}
export function hora(d) {
  // Español: reloj de 24 h (13:05:20); los demás, como se acostumbre en su región.
  return actual === "es"
    ? d.toLocaleTimeString("es-MX", { hour: "2-digit", minute: "2-digit", second: "2-digit", hourCycle: "h23" })
    : d.toLocaleTimeString(region(), { hour: "numeric", minute: "2-digit", second: "2-digit" });
}
/** Hora sin segundos (13:05 en español). */
export function horaCorta(d) {
  return actual === "es"
    ? d.toLocaleTimeString("es-MX", { hour: "2-digit", minute: "2-digit", hourCycle: "h23" })
    : d.toLocaleTimeString(region(), { hour: "numeric", minute: "2-digit" });
}
