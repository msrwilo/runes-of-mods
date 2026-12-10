import { enviar, escuchar, pedir } from "./puente.js";
import { icono, aviso } from "./piezas.js";
import * as inicio from "./pantallas/inicio.js";
import * as pendiente from "./pantallas/pendiente.js";
import * as preparacion from "./pantallas/preparacion.js";
import * as ajustes from "./pantallas/ajustes.js";
import * as zonas from "./pantallas/zonas.js";
import * as bitacora from "./pantallas/bitacora.js";
import * as conexiones from "./pantallas/conexiones.js";
import * as tienda from "./pantallas/tienda.js";
import * as festividades from "./pantallas/festividades.js";
import * as addons from "./pantallas/addons.js";
import * as personajes from "./pantallas/personajes.js";
import { t, ponerIdioma, ponerDisponibles, alCambiarIdioma } from "./idioma.js";
import { apagarTodo, salirConHoja } from "./acciones.js";

// Secciones del lanzador (flujo). El nombre sale del idioma elegido.
const SECCIONES = [
  { id: "inicio", icono: "home", pantalla: inicio },
  { id: "zonas", icono: "map-pin", pantalla: zonas },
  { id: "personajes", icono: "user", pantalla: personajes },
  { id: "conexiones", icono: "users", pantalla: conexiones },
  { id: "tienda", icono: "building-store", pantalla: tienda },
  { id: "festividades", icono: "calendar-event", pantalla: festividades },
  { id: "addons", icono: "puzzle", pantalla: addons },
  { id: "bitacora", icono: "list-details", pantalla: bitacora },
  { id: "ajustes", icono: "settings", pantalla: ajustes },
];
for (const s of SECCIONES) Object.defineProperty(s, "nombre", { get: () => t(`menu.${s.id}`) });

// Los seis estados del flujo y cómo se ven en la píldora (§5.5)
// La palabra sale del idioma elegido cada vez que se lee (getter), no al cargar el archivo.
export const ESTADOS_JUEGO = {
  apagado:     { get palabra() { return t("estadoJuego.apagado"); },     color: "var(--apagado)", icono: "power" },
  encendiendo: { get palabra() { return t("estadoJuego.encendiendo"); }, color: "var(--acento)",  icono: "loader-2", gira: true },
  listo:       { get palabra() { return t("estadoJuego.listo"); },       color: "var(--exito)",   icono: "circle-check" },
  jugando:     { get palabra() { return t("estadoJuego.jugando"); },     color: "var(--exito)",   icono: "player-play" },
  apagando:    { get palabra() { return t("estadoJuego.apagando"); },    color: "var(--acento)",  icono: "loader-2", gira: true },
  aviso:       { get palabra() { return t("estadoJuego.aviso"); },       color: "var(--aviso)",   icono: "alert-triangle" },
};

const $ = (s) => document.querySelector(s);

// Textos de la estructura fija (index.html): cada elemento dice su clave y aquí se rellenan. Se repite al cambiar de idioma.
let ventanaMaximizada = false;
function ponerTextosFijos() {
  for (const el of document.querySelectorAll("[data-titulo]")) el.title = t(el.dataset.titulo);
  for (const el of document.querySelectorAll("[data-aria]")) el.setAttribute("aria-label", t(el.dataset.aria));
  const m = $('[data-accion="maximizar"]');
  if (m) m.title = t(ventanaMaximizada ? "ventana.restaurar" : "ventana.maximizar");
}

function pintarMenu(actual) {
  const menu = $(".menu");
  menu.innerHTML = SECCIONES.map((s) => `
    <button data-seccion="${s.id}" ${s.id === actual ? 'aria-current="page"' : ""} title="${s.nombre}">
      ${icono(s.icono)}<span class="etiqueta">${s.nombre}</span>
    </button>`).join("") + `
    <div class="espacio"></div>
    <button data-plegar title="${t("menu.plegar")}">
      ${icono($(".cuerpo").classList.contains("plegado") ? "layout-sidebar-left-expand" : "layout-sidebar-left-collapse")}
      <span class="etiqueta">${t("menu.plegar")}</span>
    </button>`;
}

// Una pantalla puede pedir que se le pregunte antes de dejarla (Ajustes con cambios sin guardar).
let guardia = null;
export function ponerGuardia(f) { guardia = f; }

/** Cambia de sección. opciones se le pasa a la pantalla (por ejemplo, Bitácora en el último error). */
export async function ir(id, opciones = {}) {
  if (guardia && !(await guardia())) return;
  guardia = null;
  $(".cuerpo").classList.remove("sin-menu");
  const s = SECCIONES.find((x) => x.id === id) ?? SECCIONES[0];
  pintarMenu(s.id);
  const contenido = $(".contenido");
  contenido.innerHTML = `<div class="pantalla"></div>`;
  s.pantalla.mostrar(contenido.firstElementChild, s, opciones);
}

/** Preparación: columna sin menú (brief). «desde» = paso en que empieza (0 a 3). */
export async function abrirPreparacion(desde = 0) {
  const app = await pedir("app.estado");
  $(".cuerpo").classList.add("sin-menu");
  const contenido = $(".contenido");
  contenido.innerHTML = `<div class="pantalla ancha"></div>`;
  preparacion.mostrar(contenido.firstElementChild, { inicial: desde, carpeta: app.carpetaJuego, alTerminar: () => ir("inicio") });
}

// La píldora no se pinta hasta que el idioma esté cargado (si no, saldrían las claves); se recuerda el último estado.
let estadoActual = "apagado";
let idiomaListo = false;
export function ponerEstado(clave) {
  estadoActual = clave;
  if (!idiomaListo) return;
  const e = ESTADOS_JUEGO[clave];
  const p = $(".pildora");
  p.style.setProperty("--color-estado", e.color);
  p.innerHTML = `<span class="punto"></span>${icono(e.icono, e.gira ? "gira" : "")}<span>${e.palabra}</span>`;
  p.dataset.estado = clave;
}

function iniciar() {
  // Menú
  $(".menu").addEventListener("click", (e) => {
    const b = e.target.closest("button");
    if (!b) return;
    if (b.hasAttribute("data-plegar")) {
      $(".cuerpo").classList.toggle("plegado");
      pintarMenu(document.querySelector('.menu [aria-current="page"]')?.dataset.seccion);
    } else ir(b.dataset.seccion);
  });

  // Barra de título propia: arrastrar, doble clic para maximizar, botones de ventana (V7)
  const zonaArrastre = (e) => e.target.closest(".arrastre, .nombre, .barra") && !e.target.closest("button");
  $(".barra").addEventListener("mousedown", (e) => { if (e.button === 0 && zonaArrastre(e) && e.detail === 1) enviar("ventana.arrastrar"); });
  $(".barra").addEventListener("dblclick", (e) => { if (zonaArrastre(e)) enviar("ventana.maximizar"); });
  $(".barra .ventana").addEventListener("click", (e) => {
    const b = e.target.closest("button");
    if (b) enviar(`ventana.${b.dataset.accion}`);
  });
  $(".borde-arriba").addEventListener("mousedown", (e) => {
    const lado = e.target.dataset.lado;
    if (e.button === 0 && lado) enviar("ventana.redimensionar", lado);
  });
  escuchar("ventana.estado", (m) => {
    $(".app").classList.toggle("maximizada", m.maximizada);
    $('[data-accion="maximizar"]').innerHTML = icono(m.maximizada ? "squares" : "square", "chico");
    ventanaMaximizada = !!m.maximizada;
    ponerTextosFijos();
  });

  // La píldora de la barra de título es el interruptor: apagado o con aviso, enciende todo; listo o jugando, apaga todo (con su hoja
  // de confirmación); encendiendo, cancela. Ya no lleva a Inicio (Wilo, 7 dic 2026).
  $(".pildora").addEventListener("click", async () => {
    if (estadoActual === "apagado" || estadoActual === "aviso") {
      const r = await pedir("servidor.encender");
      if (!r.ok) aviso("aviso", r.frase);
    } else if (estadoActual === "listo" || estadoActual === "jugando") apagarTodo();
    else if (estadoActual === "encendiendo") enviar("servidor.cancelar");
  });

  escuchar("hola", (m) => { document.title = m.nombre; $(".version").textContent = m.version; });

  ponerEstado("apagado");
  // La píldora sigue al servidor en cualquier sección
  escuchar("servidor.progreso", (m) => ponerEstado(ESTADOS_JUEGO[m.estado] ? m.estado : "apagado"));
  // Avisos de zonas que llegan solos (abrió, falló, se cerró por vacía), en cualquier sección
  escuchar("zonas.aviso", (m) => aviso(m.tipo, m.frase));
  // Menú de la bandeja (paso 9, tanda B): el C# abre la ventana y pide esto.
  escuchar("bandeja.inicio", () => { if (!$(".cuerpo").classList.contains("sin-menu")) ir("inicio"); });
  escuchar("bandeja.apagar", async () => { await ir("inicio"); apagarTodo(); });
  escuchar("bandeja.salir", async () => { if (!$(".cuerpo").classList.contains("sin-menu")) await ir("inicio"); salirConHoja(); });
  enviar("hola");
  // Al cambiar el idioma, el menú se vuelve a pintar (la pantalla abierta se repinta sola si lo necesita).
  alCambiarIdioma(() => {
    const actual = document.querySelector('.menu [aria-current="page"]')?.dataset.seccion;
    if (!$(".cuerpo").classList.contains("sin-menu")) pintarMenu(actual);
    ponerTextosFijos();
    ponerEstado(estadoActual);
  });
  // Sin ajustes: preparación desde el principio. Con ajustes, Inicio (avisa si falta el permiso).
  pedir("app.estado").then(async (app) => {
    ponerDisponibles(app.idiomas);
    await ponerIdioma(app.idioma ?? "es");
    idiomaListo = true;
    ponerTextosFijos();
    ponerEstado(estadoActual);
    return app.hayAjustes ? ir("inicio") : abrirPreparacion(0);
  });
}

// Actualización desde GitHub (publicar, paso 11): si hay versión nueva, aparece un botón junto a la versión.
async function revisarActualizacion() {
  let r;
  try { r = await pedir("actualizacion.revisar"); } catch { return; }
  if (!r?.ok || !r.hayNueva) return;
  const boton = document.createElement("button");
  boton.className = "actualizar";
  boton.textContent = t("app.actualizar", { version: r.version });
  boton.style.cssText = "background:var(--boton-principal-fondo);color:var(--boton-principal-texto);border:0;border-radius:var(--radio-control);padding:6px 14px;font:inherit;cursor:pointer;margin-right:12px;";
  boton.addEventListener("click", async () => {
    boton.disabled = true;
    boton.textContent = t("app.actualizando");
    const i = await pedir("actualizacion.instalar");
    if (i?.ok) { enviar("app.salir"); return; }
    boton.disabled = false;
    boton.textContent = t("app.actualizar", { version: r.version });
    aviso("peligro", t("app.actualizarFallo", { error: i?.error ?? "" }));
  });
  document.querySelector(".barra .version")?.before(boton);
}
iniciar();
revisarActualizacion();
