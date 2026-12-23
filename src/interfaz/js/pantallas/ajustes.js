import { icono, estado, hoja, aviso, selector } from "../piezas.js";
import { pedir, enviar, escuchar } from "../puente.js";
import { ir as irA } from "../app.js";
import { ponerGuardia } from "../app.js";
import { t, idiomasDisponibles, ponerIdioma } from "../idioma.js";

// Ajustes (flujo, paso 9): formulario de una columna. Los cambios quedan en un borrador hasta pulsar
// «Guardar» en la barra de cambios sin guardar; «Descartar» vuelve a lo guardado. Si se sale de la
// pantalla con cambios, se pregunta antes. «Preparación» se queda como estaba (paso 4).
// Los sí/no usan el selector con «Sí» y «No» mientras la guía no tenga interruptor (Piezas que faltan).

const CAMPOS = ["personajeDBID", "apagarAlCerrarJuego", "abrirXpadder", "minutosZonaVacia", "idioma", "idiomaJuego", "idiomaServidor", "abrirConWindows", "carpetaJuego", "ventanaDificultad", "instanciaSql"];

export async function mostrar(el) {
  el.innerHTML = `
    <div class="pila ajustes">
      <div class="fila">${icono("settings")}<h1></h1></div>
      <div class="fila">${icono("loader-2", "gira")}<span class="secundario"></span></div>
    </div>`;
  el.querySelector("h1").textContent = t("ajustes.titulo");
  el.querySelector(".secundario").textContent = t("comun.revisando");

  // Cada pintada lleva su número: los oyentes de una pintada vieja (antes de cambiar el idioma) se apagan solos.
  const pintada = (el._pintada = (el._pintada ?? 0) + 1);
  const vigente = () => el.isConnected && el._pintada === pintada;
  const leidos = await pedir("ajustes.leer");
  let guardado = Object.fromEntries(CAMPOS.map((c) => [c, leidos[c]]));
  let borrador = { ...guardado };
  const distinto = () => CAMPOS.some((c) => borrador[c] !== guardado[c]);

  el.innerHTML = `
    <div class="pila ajustes">
      <div class="fila">${icono("settings")}<h1></h1></div>
      <section class="seccion" data-s="personaje"><h2></h2><p class="secundario"></p><div data-personajes></div></section>
      <section class="seccion" data-s="alCerrar"><h2></h2><div data-apagar></div><div data-xpadder></div></section>
      <section class="seccion" data-s="zonas"><h2></h2><div data-minutos></div><div data-dificultad></div></section>
      <section class="seccion" data-s="idioma"><h2></h2><div data-idioma></div><div data-servidor></div></section>
      <section class="seccion" data-s="windows"><h2></h2><div data-windows></div><div data-sql></div></section>
      <section class="seccion" data-s="carpetas"><h2></h2><div class="campo"><label></label>
        <div class="fila"><span class="ruta">${icono("folder", "chico")}<span data-carpeta></span></span>
        <button type="button" class="boton secundario" data-elegir>${icono("folder", "chico")}<span></span></button></div></div></section>
      <section class="seccion" data-preparacion><h2></h2></section>
      <section class="seccion" data-s="acerca"><h2></h2>
        <div class="fila"><span data-version></span>
        <button type="button" class="boton secundario" data-novedades>${icono("news", "chico")}<span></span></button></div></section>
      <div class="barra-cambios" role="region" hidden>
        <span class="estado aviso">${icono("alert-triangle")}</span><span class="texto"></span>
        <button type="button" class="boton secundario" data-descartar></button>
        <button type="button" class="boton principal" data-guardar></button>
      </div>
    </div>`;
  const $ = (s) => el.querySelector(s);
  $("h1").textContent = t("ajustes.titulo");
  for (const [s, clave] of [["personaje", "ajustes.personaje"], ["alCerrar", "ajustes.alCerrar"], ["zonas", "ajustes.zonas"],
    ["idioma", "ajustes.idioma"], ["windows", "ajustes.windows"], ["carpetas", "ajustes.carpetas"], ["acerca", "ajustes.acerca"]])
    $(`[data-s="${s}"] h2`).textContent = t(clave);
  $('[data-s="personaje"] .secundario').textContent = t("ajustes.personaje.explica");
  $('[data-s="carpetas"] label').textContent = t("ajustes.carpeta.campo");
  $("[data-elegir] span").textContent = t("ajustes.carpeta.elegir");
  $("[data-version]").textContent = t("ajustes.version", { version: leidos.version });
  $("[data-novedades] span").textContent = t("ajustes.novedades");
  $(".barra-cambios .texto").textContent = t("ajustes.sinGuardar");
  $("[data-descartar]").textContent = t("ajustes.descartar");
  $("[data-guardar]").textContent = t("ajustes.guardar");

  const barra = $(".barra-cambios");
  const revisar = () => { barra.hidden = !distinto(); };
  const cambiar = (campo) => (v) => { borrador[campo] = v; revisar(); };
  const SI_NO = [{ valor: true, texto: t("comun.si") }, { valor: false, texto: t("comun.no") }];

  // Sí/No y listas: selectores con su explicación debajo
  const campo = (lugar, etiqueta, explica, opciones, clave) => {
    const caja = $(lugar);
    const sel = document.createElement("div");
    caja.append(sel);
    selector(sel, { etiqueta: t(etiqueta), opciones, valor: borrador[clave], alCambiar: cambiar(clave) });
    if (explica) { const p = document.createElement("p"); p.className = "pista"; p.textContent = t(explica); caja.append(p); }
  };
  const pintarCampos = () => {
    for (const s of ["[data-apagar]", "[data-xpadder]", "[data-minutos]", "[data-dificultad]", "[data-idioma]", "[data-servidor]", "[data-windows]", "[data-sql]"]) $(s).innerHTML = "";
    campo("[data-apagar]", "ajustes.alCerrar.campo", "ajustes.alCerrar.explica", SI_NO, "apagarAlCerrarJuego");
    campo("[data-xpadder]", "ajustes.xpadder.campo", "ajustes.xpadder.explica", SI_NO, "abrirXpadder");
    campo("[data-minutos]", "ajustes.zonas.campo", "ajustes.zonas.explica",
      [{ valor: 0, texto: t("ajustes.zonas.nunca") }, ...[5, 10, 30].map((n) => ({ valor: n, texto: t("ajustes.zonas.minutos", { n }) }))],
      "minutosZonaVacia");
    campo("[data-dificultad]", "ajustes.dificultad.campo", "ajustes.dificultad.explica", SI_NO, "ventanaDificultad");
    // Un solo idioma: el del juego (y su región). Al elegirlo cambian también la ventana de Runes Of Mods y el servidor.
    if (leidos.idiomasJuego?.length) {
      const caja = $("[data-idioma]"), sel = document.createElement("div");
      caja.append(sel);
      const alElegir = (codigo) => {
        borrador.idiomaJuego = codigo;
        borrador.idioma = leidos.idiomasJuego.find((i) => i.codigo === codigo)?.app ?? borrador.idioma;
        revisar();
      };
      selector(sel, { etiqueta: t("ajustes.idioma.campo"), opciones: leidos.idiomasJuego.map((i) => ({ valor: i.codigo, texto: i.nombre })), valor: borrador.idiomaJuego, alCambiar: alElegir });
      const p = document.createElement("p"); p.className = "pista"; p.textContent = t("ajustes.idioma.explica"); caja.append(p);
    } else campo("[data-idioma]", "ajustes.idioma.campo", "ajustes.idioma.explica", idiomasDisponibles(), "idioma");
    // El del servidor va aparte: puede ser distinto al del cliente.
    if (leidos.idiomasJuego?.length && leidos.idiomaServidor)
      campo("[data-servidor]", "ajustes.idioma.servidor.campo", "ajustes.idioma.servidor.explica", leidos.idiomasJuego.map((i) => ({ valor: i.codigo, texto: i.nombre })), "idiomaServidor");
    campo("[data-windows]", "ajustes.windows.campo", "ajustes.windows.explica", SI_NO, "abrirConWindows");
    // Solo se pregunta si hay más de una instancia de SQL instalada.
    if (leidos.instanciasSql?.length > 1)
      campo("[data-sql]", "ajustes.sql.campo", "ajustes.sql.explica", leidos.instanciasSql.map((i) => ({ valor: i, texto: i })), "instanciaSql");
    $("[data-carpeta]").textContent = borrador.carpetaJuego;
  };
  pintarCampos();

  // Personaje: desde el 6 dic 2026 se elige en la pestaña Personajes (allí también se borran y recuperan).
  const pintarPersonajes = () => {
    const caja = $("[data-personajes]");
    caja.innerHTML = `<div class="fila"><span class="secundario"></span><button type="button" class="boton secundario">${icono("user", "chico")}<span></span></button></div>`;
    caja.querySelector(".secundario").textContent = t("ajustes.personaje.enPestana");
    caja.querySelector(".boton span").textContent = t("ajustes.personaje.ir");
    caja.querySelector(".boton").addEventListener("click", () => irA("personajes"));
  };
  pintarPersonajes();

  // Carpeta del juego: el diálogo de Windows contesta con la revisión de la carpeta
  const quitarOyente = escuchar("preparacion.revisarCarpeta", (m) => {
    if (!vigente()) return quitarOyente();
    if (!m.completa) return aviso("aviso", t("ajustes.carpeta.sinJuego"));
    borrador.carpetaJuego = m.carpeta;
    $("[data-carpeta]").textContent = m.carpeta;
    revisar();
  });
  $("[data-elegir]").addEventListener("click", () => enviar("preparacion.elegirCarpeta"));

  // Barra de cambios sin guardar
  $("[data-descartar]").addEventListener("click", () => {
    const personajeCambio = borrador.personajeDBID !== guardado.personajeDBID;
    borrador = { ...guardado };
    pintarCampos();
    if (personajeCambio) pintarPersonajes();
    revisar();
  });
  $("[data-guardar]").addEventListener("click", async () => {
    const cambios = Object.fromEntries(CAMPOS.filter((c) => borrador[c] !== guardado[c]).map((c) => [c, borrador[c]]));
    const boton = $("[data-guardar]");
    boton.disabled = true;
    const r = await pedir("ajustes.guardar", cambios);
    boton.disabled = false;
    if (!r.ok) return aviso("peligro", r.frase);
    const otroIdioma = "idioma" in cambios;
    guardado = { ...borrador };
    revisar();
    if (otroIdioma) { await ponerIdioma(guardado.idioma); ponerGuardia(null); await mostrar(el); }
    aviso("exito", t("ajustes.guardado"));
  });

  // Salir con cambios: preguntar antes (app.js llama a esta guardia al cambiar de sección)
  ponerGuardia(async () => !vigente() || !distinto() || hoja({
    titulo: t("ajustes.salirSinGuardar.titulo"), frase: t("ajustes.salirSinGuardar.frase"),
    confirmar: t("ajustes.salirSinGuardar.si"), cancelar: t("comun.cancelar"),
  }));

  $("[data-novedades]").addEventListener("click", verNovedades);
  await pintarPreparacion($("[data-preparacion]"));
}

async function pintarPreparacion(sec) {
  const titulo = `<h2>${t("ajustes.preparacion")}</h2>`;
  const e = await pedir("permiso.estado");
  if (!e.disponible) { sec.innerHTML = `${titulo}<p class="vacio">${t("ajustes.noDisponible")}</p>`; return; }
  sec.innerHTML = `
    ${titulo}
    <div class="fila">${e.tienePermiso ? estado("exito", t("ajustes.conPermiso")) : estado("aviso", t("ajustes.sinPermiso"))}
      <span>${t(e.tienePermiso ? "ajustes.conPermiso.frase" : "ajustes.sinPermiso.frase")}</span></div>
    <ul class="piezas">${e.servicios.map((s) => `<li>${s.manual ? estado("exito", t("ajustes.manual")) : estado("apagado", t("ajustes.solo"))}<span><b></b> <span class="secundario"></span></span></li>`).join("")}</ul>
    <div class="fila">
      ${e.hayRespaldo ? `<button class="boton peligroso" data-deshacer>${icono("alert-triangle", "chico")}${t("ajustes.deshacer")}</button>` : ""}
    </div>`;
  sec.querySelectorAll(".piezas li").forEach((li, i) => {
    li.querySelector("b").textContent = e.servicios[i].nombre + ":";
    li.querySelector(".secundario").textContent = e.servicios[i].inicio;
  });
  sec.querySelector("[data-deshacer]")?.addEventListener("click", async () => {
    const si = await hoja({ titulo: t("ajustes.deshacer"), frase: t("ajustes.deshacer.frase"), confirmar: t("ajustes.deshacer"), cancelar: t("comun.cancelar") });
    if (!si) return;
    const r = await pedir("permiso.deshacer");
    if (r.ok) { aviso("exito", r.frase); setTimeout(() => enviar("app.salir"), 2500); }
    else aviso(r.cancelado ? "aviso" : "peligro", r.frase);
    pintarPreparacion(sec);
  });
}

/** Hoja con NOVEDADES.md. Se muestra como texto con títulos, listas y negritas; nada de HTML del archivo. */
async function verNovedades() {
  const r = await pedir("app.novedades");
  if (!r.ok) return aviso("aviso", t("novedades.noHay"));
  const contenido = document.createElement("div");
  contenido.className = "novedades";
  contenido.innerHTML = markdownSencillo(r.texto);
  await hoja({ titulo: t("novedades.titulo"), frase: t("novedades.frase"), confirmar: t("comun.cerrar"), tipo: "principal", contenido, ancha: true, soloConfirmar: true });
}

const escapar = (s) => s.replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const enLinea = (s) => escapar(s).replace(/\*\*(.+?)\*\*/g, "<b>$1</b>").replace(/`([^`]+)`/g, "<code>$1</code>");

/** Títulos (##), viñetas (- y sangría de dos espacios) y párrafos. El primer «# » se omite: la hoja ya tiene título. */
export function markdownSencillo(texto) {
  const salida = [];
  let lista = 0;
  const cerrarListas = (hasta = 0) => { while (lista > hasta) { salida.push("</ul>"); lista--; } };
  for (const linea of texto.split(/\r?\n/)) {
    const vineta = linea.match(/^(\s*)- (.*)$/);
    if (vineta) {
      const nivel = Math.floor(vineta[1].length / 2) + 1;
      while (lista < nivel) { salida.push("<ul>"); lista++; }
      cerrarListas(nivel);
      salida.push(`<li>${enLinea(vineta[2])}</li>`);
      continue;
    }
    cerrarListas();
    if (/^# /.test(linea)) continue;
    const titulo = linea.match(/^#{2,3} (.*)$/);
    if (titulo) salida.push(`<h3>${enLinea(titulo[1])}</h3>`);
    else if (linea.trim()) salida.push(`<p>${enLinea(linea)}</p>`);
  }
  cerrarListas();
  return salida.join("");
}
