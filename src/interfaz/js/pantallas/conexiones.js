import { icono, estado } from "../piezas.js";
import { pedir } from "../puente.js";
import { t, horaCorta } from "../idioma.js";

// Conexiones (flujo, paso 9, tanda B): quién está dentro — cuenta, personaje, zona y desde cuándo.
// Sin botones: las acciones (invitar, bloquear, dar GM) llegan con el módulo 4.
// Se refresca cada 15 s mientras la pantalla está a la vista.
const CADA = 15000;

export async function mostrar(el, seccion) {
  el.innerHTML = `
    <div class="pila conexiones">
      <div class="fila entre">
        <div class="fila">${icono(seccion.icono)}<h1></h1></div>
        <span class="secundario" data-cuantos></span>
      </div>
      <p class="secundario" data-explica></p>
      <div data-lista><div class="fila">${icono("loader-2", "gira")}<span class="secundario"></span></div></div>
    </div>`;
  el.querySelector("h1").textContent = t("conexiones.titulo");
  el.querySelector("[data-explica]").textContent = t("conexiones.explica");
  el.querySelector("[data-lista] .secundario").textContent = t("comun.revisando");

  const refrescar = async () => {
    if (!el.isConnected) return;
    const r = await pedir("conexiones.leer");
    if (!el.isConnected) return;
    pintar(el, r);
    setTimeout(refrescar, CADA);
  };
  refrescar();
}

function pintar(el, r) {
  const lista = el.querySelector("[data-lista]");
  const cuantos = el.querySelector("[data-cuantos]");
  cuantos.textContent = "";

  if (!r.ok) {
    lista.innerHTML = `<div class="fila nota">${estado("peligro", t("bitacora.error"))}<span class="frase"></span></div>`;
    lista.querySelector(".frase").textContent = r.frase ?? "";
    return;
  }
  if (!r.encendido || !r.conexiones.length) {
    lista.innerHTML = `
      <div class="vacio pila centro">
        ${icono(r.encendido ? "users" : "power", "grande")}
        <h2></h2>
        <p class="secundario"></p>
      </div>`;
    lista.querySelector("h2").textContent = t("conexiones.nadie");
    lista.querySelector("p").textContent = r.encendido ? t("conexiones.nadie.explica") : t("conexiones.apagado");
    return;
  }

  const n = r.conexiones.length;
  cuantos.textContent = n === 1 ? t("conexiones.uno") : t("conexiones.varios", { n });
  lista.innerHTML = `<div class="rejilla"></div>`;
  const rejilla = lista.firstElementChild;
  for (const c of r.conexiones) rejilla.append(tarjeta(c));
}

function tarjeta(c) {
  const div = document.createElement("div");
  div.className = "tarjeta conexion" + (c.tuya ? " tuya" : "");
  div.innerHTML = `
    <div class="fila entre">
      <div class="fila">${icono(c.personaje ? "user" : "loader-2", c.personaje ? "" : "gira")}<strong data-nombre></strong></div>
      ${c.tuya ? `<span class="chip-tuya"></span>` : ""}
    </div>
    <ul class="lista-llana datos-conexion">
      <li>${icono("shield-check", "chico")}<span data-cuenta></span></li>
      <li>${icono("map-pin", "chico")}<span data-zona></span></li>
      <li>${icono("clock", "chico")}<span data-desde></span></li>
    </ul>`;
  const $ = (s) => div.querySelector(s);
  $("[data-nombre]").textContent = c.personaje ?? t("conexiones.eligiendo");
  if (c.tuya) $(".chip-tuya").textContent = t("conexiones.tu");
  $("[data-cuenta]").textContent = t("conexiones.cuenta", { cuenta: c.cuenta });
  $("[data-zona]").textContent = c.zona == null
    ? t("conexiones.sinZona")
    : c.zonaNombre ?? t("conexiones.zona", { numero: c.zona });

  const desde = new Date(c.desde);
  const minutos = Math.max(0, Math.round((Date.now() - desde.getTime()) / 60000));
  const tiempo = minutos < 60
    ? t("conexiones.tiempo.min", { n: minutos })
    : t("conexiones.tiempo.horas", { h: Math.floor(minutos / 60), m: minutos % 60 });
  $("[data-desde]").textContent = t(c.aproximado ? "conexiones.desdeAprox" : "conexiones.desde", { hora: horaCorta(desde), tiempo });
  if (c.aproximado) $("[data-desde]").title = t("conexiones.aprox.explica");
  return div;
}
