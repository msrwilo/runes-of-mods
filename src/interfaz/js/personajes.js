import { icono, hoja } from "./piezas.js";
import { pedir } from "./puente.js";
import { t } from "./idioma.js";

const texto = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

export function claseYNivel(p) {
  const sub = p.claseSub ? ` · ${texto(p.claseSub)} ${p.nivelSub}` : "";
  return `${texto(p.clase)} ${p.nivel}${sub}`;
}

/** Tarjeta de personaje (§4.1): nombre a 20 px, clase y nivel, zona donde quedó. */
export function tarjetaPersonaje(p, { elegible = false, elegida = false } = {}) {
  return `
    <div class="tarjeta personaje ${elegible ? "elegible" : ""} ${elegida ? "elegida" : ""}" data-dbid="${p.dbid}"
         ${elegible ? `role="radio" tabindex="0" aria-checked="${elegida}"` : ""}>
      <div class="fila entre"><h3>${texto(p.nombre)}</h3>${elegida ? icono("circle-check", "acento") : ""}</div>
      <div class="dato">${icono("user", "chico")}<span>${claseYNivel(p)}</span></div>
      <div class="dato">${icono("map-pin", "chico")}<span>${texto(p.zonaNombre)} <span class="pista">(${t("zonas.zona", { n: p.zona })})</span></span></div>
    </div>`;
}

/** Rejilla de tarjetas para elegir; llama alElegir(dbid) al pulsar una. */
export function rejillaPersonajes(el, personajes, elegido, alElegir) {
  const pintar = (actual) => {
    el.innerHTML = `<div class="rejilla" role="radiogroup" aria-label="${t("personajes.aria")}">${personajes.map((p) => tarjetaPersonaje(p, { elegible: true, elegida: p.dbid === actual })).join("")}</div>`;
  };
  pintar(elegido);
  const elegir = (tarjeta) => { if (!tarjeta) return; const dbid = Number(tarjeta.dataset.dbid); pintar(dbid); el.querySelector(`[data-dbid="${dbid}"]`)?.focus(); alElegir(dbid); };
  el.addEventListener("click", (e) => elegir(e.target.closest("[data-dbid]")));
  el.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); elegir(e.target.closest("[data-dbid]")); } });
}

/** Hoja «Tu personaje». Devuelve el dbid elegido o null si se cancela. */
export async function hojaPersonaje(personajes, actual) {
  let elegido = actual;
  const contenido = document.createElement("div");
  rejillaPersonajes(contenido, personajes, actual, (d) => { elegido = d; });
  const si = await hoja({ titulo: t("personajes.hojaTitulo"), frase: t("ajustes.personaje.explica"), confirmar: t("personajes.usar"), tipo: "principal", contenido, ancha: true });
  if (!si || !elegido || elegido === actual) return null;
  const r = await pedir("personaje.elegir", elegido);
  return r.ok ? elegido : null;
}
