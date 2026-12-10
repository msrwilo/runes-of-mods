import { icono, estado, hoja, aviso } from "../piezas.js";
import { pedir } from "../puente.js";
import { t, numero } from "../idioma.js";
import { claseYNivel } from "../personajes.js";

// Personajes (6 dic 2026): todos los de la base, con cuál se abre el juego, borrar y recuperar.
// Borrar es lo mismo que hace el juego (la fila queda en la base marcada como borrada), así que siempre se puede recuperar.
// Solo con el servidor apagado y con copia previa de la base; nunca el personaje con el que se juega.
// Crear cuentas y personajes llega con el chat 5 del plan (Conectar y cuentas).
const texto = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

export async function mostrar(el, seccion) {
  el.innerHTML = `
    <div class="pila personajes-pantalla">
      <div class="fila entre">
        <div class="fila">${icono(seccion.icono)}<h1></h1></div>
        <span class="secundario" data-cuantos></span>
      </div>
      <p class="secundario" data-explica></p>
      <div data-aviso></div>
      <div class="fila herramientas" data-herramientas hidden>
        <div class="campo buscador">
          <label for="buscar-personaje" class="oculto" data-etiqueta></label>
          <div class="con-icono">${icono("search")}<input id="buscar-personaje" type="text" autocomplete="off"></div>
        </div>
        <div class="segmentos" role="group" data-segmentos>
          <button class="segmento" data-vista="vigentes" aria-pressed="true"></button>
          <button class="segmento" data-vista="borrados" aria-pressed="false"></button>
        </div>
      </div>
      <div data-lista><div class="fila">${icono("loader-2", "gira")}<span class="secundario"></span></div></div>
    </div>`;
  const $ = (s) => el.querySelector(s);
  $("h1").textContent = t("personajes.titulo");
  $("[data-explica]").textContent = t("personajes.explica");
  $("[data-etiqueta]").textContent = t("personajes.buscar");
  $("#buscar-personaje").placeholder = t("personajes.buscar");
  $('[data-vista="vigentes"]').textContent = t("personajes.vigentes");
  $('[data-vista="borrados"]').textContent = t("personajes.borrados");
  $("[data-lista] .secundario").textContent = t("comun.revisando");

  const vista = { datos: null, borrados: false, texto: "" };

  async function cargar() {
    const r = await pedir("personajes.lista");
    if (!el.isConnected) return;
    vista.datos = r;
    pintar();
  }

  function pintar() {
    const r = vista.datos;
    const lista = $("[data-lista]");
    if (!r.ok) {
      $("[data-herramientas]").hidden = true;
      lista.innerHTML = `<div class="vacio pila centro">${icono("database", "grande")}<h2></h2><p class="secundario"></p></div>`;
      lista.querySelector("h2").textContent = t("personajes.sinBase");
      lista.querySelector("p").textContent = r.apagada ? t("ajustes.personaje.sinBase") : r.frase ?? "";
      return;
    }
    $("[data-herramientas]").hidden = false;
    $("[data-cuantos]").textContent = t("personajes.cuantos", { n: numero(r.vigentes.length), m: numero(r.borrados.length) });
    const avisoEl = $("[data-aviso]");
    avisoEl.innerHTML = "";
    if (r.servidorEncendido) {
      avisoEl.innerHTML = `<div class="fila nota">${estado("aviso", t("aviso.aviso"))}<span class="frase"></span></div>`;
      avisoEl.querySelector(".frase").textContent = t("personajes.conServidor");
    }
    const q = vista.texto.toLowerCase();
    const todos = vista.borrados ? r.borrados : r.vigentes;
    const mostrar = todos.filter((p) => !q || `${p.nombre} ${p.cuenta} ${p.clase} ${p.zonaNombre}`.toLowerCase().includes(q));
    if (!mostrar.length) {
      lista.innerHTML = `<div class="vacio pila centro">${icono("user", "grande")}<h2></h2></div>`;
      lista.querySelector("h2").textContent = vista.borrados ? t("personajes.vacio.borrados") : t("personajes.vacio");
      return;
    }
    // Agrupados por cuenta: así se ve de quién es cada uno.
    const cuentas = [...new Set(mostrar.map((p) => p.cuenta))];
    lista.innerHTML = cuentas.map((c) => `
      <section class="seccion-personajes">
        <h2>${icono("users", "chico")}<span>${texto(t("personajes.cuenta", { cuenta: c }))}</span></h2>
        <div class="rejilla">${mostrar.filter((p) => p.cuenta === c).map((p) => tarjeta(p, r)).join("")}</div>
      </section>`).join("");
  }

  function tarjeta(p, r) {
    const juega = p.dbid === r.elegido;
    const salida = p.ultimaSalida ? new Date(p.ultimaSalida).toLocaleString() : t("personajes.nunca");
    const chips = [
      juega ? estado("exito", t("personajes.juegas")) : "",
      p.esGM ? `<span class="chip-tuya">GM</span>` : "",
      vista.borrados ? estado("apagado", t("personajes.borrado")) : "",
    ].join("");
    const botones = vista.borrados
      ? `<button type="button" class="boton principal" data-recuperar="${p.dbid}">${icono("arrow-back-up", "chico")}<span>${t("personajes.recuperar")}</span></button>`
      : `${juega ? "" : `<button type="button" class="boton principal" data-elegir="${p.dbid}">${icono("player-play", "chico")}<span>${t("personajes.jugarCon")}</span></button>`}
         <button type="button" class="boton secundario" data-borrar="${p.dbid}" ${juega ? "disabled" : ""}>${t("personajes.borrar")}</button>`;
    return `
      <div class="tarjeta personaje ficha ${juega ? "elegida" : ""}">
        <div class="fila entre"><h3>${texto(p.nombre)}</h3><div class="fila chips">${chips}</div></div>
        <div class="dato">${icono("user", "chico")}<span>${claseYNivel(p)} · ${texto(p.raza)}</span></div>
        <div class="dato">${icono("map-pin", "chico")}<span>${texto(p.zonaNombre)} <span class="pista">(${t("zonas.zona", { n: p.zona })})</span></span></div>
        <div class="dato">${icono("clock", "chico")}<span>${texto(t("personajes.salida", { cuando: salida }))}</span></div>
        <div class="acciones-detalle">${botones}</div>
      </div>`;
  }

  const buscar = (dbid) => [...(vista.datos?.vigentes ?? []), ...(vista.datos?.borrados ?? [])].find((p) => p.dbid === dbid);

  async function elegir(dbid, boton) {
    boton.disabled = true;
    const r = await pedir("personaje.elegir", dbid);
    if (!el.isConnected) return;
    aviso(r.ok ? "exito" : "peligro", r.ok ? t("personajes.ok.elegido", { nombre: buscar(dbid)?.nombre ?? "" }) : t("personajes.err.elegir"));
    cargar();
  }

  async function cambiar(orden, dbid, boton) {
    const p = buscar(dbid);
    if (!p) return;
    const borrar = orden === "personaje.borrar";
    const si = await hoja({
      titulo: t(borrar ? "personajes.borrar.titulo" : "personajes.recuperar.titulo", { nombre: p.nombre }),
      frase: t(borrar ? "personajes.borrar.frase" : "personajes.recuperar.frase", { nombre: p.nombre, cuenta: p.cuenta }),
      confirmar: t(borrar ? "personajes.borrar" : "personajes.recuperar"),
      tipo: borrar ? "peligroso" : "principal",
    });
    if (!si) return;
    boton.disabled = true;
    const r = await pedir(orden, { dbid, nombre: p.nombre });
    if (!el.isConnected) return;
    boton.disabled = false;
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) cargar();
  }

  $("[data-lista]").addEventListener("click", (e) => {
    const b = e.target.closest("[data-elegir], [data-borrar], [data-recuperar]");
    if (!b) return;
    if (b.dataset.elegir) elegir(Number(b.dataset.elegir), b);
    else if (b.dataset.borrar) cambiar("personaje.borrar", Number(b.dataset.borrar), b);
    else cambiar("personaje.recuperar", Number(b.dataset.recuperar), b);
  });
  $("#buscar-personaje").addEventListener("input", (e) => { vista.texto = e.target.value.trim(); if (vista.datos?.ok) pintar(); });
  $("[data-segmentos]").addEventListener("click", (e) => {
    const b = e.target.closest("[data-vista]");
    if (!b) return;
    vista.borrados = b.dataset.vista === "borrados";
    for (const s of el.querySelectorAll("[data-vista]")) s.setAttribute("aria-pressed", String(s === b));
    if (vista.datos?.ok) pintar();
  });
  cargar();
}
