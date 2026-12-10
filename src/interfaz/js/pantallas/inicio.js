import { icono, estado, aviso } from "../piezas.js";
import { pedir, escuchar, enviar } from "../puente.js";
import { ESTADOS_JUEGO, abrirPreparacion, ponerEstado, ir } from "../app.js";
import { t, unir } from "../idioma.js";
import { apagarTodo } from "../acciones.js";
import { tarjetaPersonaje, hojaPersonaje } from "../personajes.js";

// Inicio (flujo y brief): una sola cosa grande al centro, el estado; debajo, la lista de pasos,
// el personaje y los botones que tocan a ese estado. «Jugar» enciende y abre el juego (paso 6); al cerrar el
// juego hay una cuenta atrás con «Dejar encendido».
const ICONO_PASO = { base: "database", servidor: "server", zona: "map-pin", juego: "player-play" };
const PALABRA_PASO = {
  espera: () => `<span class="estado apagado">${icono("clock")}${t("estado.enEspera")}</span>`,
  curso:  () => `<span class="estado acento">${icono("loader-2", "gira")}${t("estado.enCurso")}</span>`,
  listo:  () => estado("exito", t("estado.listo")),
  fallo:  () => estado("peligro", t("estado.fallo")),
};
const texto = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

export async function mostrar(el) {
  el.innerHTML = `
    <div class="inicio pila">
      <div class="estado-grande" data-estado></div>
      <p class="secundario frase-estado" data-frase></p>
      <ol class="pasos en-inicio" data-pasos aria-label="${t("inicio.pasosAria")}" aria-live="polite" hidden></ol>
      <div data-aviso-preparacion></div>
      <div data-personaje><div class="fila">${icono("loader-2", "gira")}<span class="secundario">${t("inicio.leyendoPersonaje")}</span></div></div>
      <div class="fila botones" data-botones></div>
      <div class="nota pila construccion" data-prueba>
        <div class="fila">${icono("info-circle")}<span>${t("inicio.soloConstruccion")}</span></div>
        <div class="fila"><button class="boton secundario" data-probar>${icono("server", "chico")}${t("inicio.probar")}</button></div>
        <div data-resultado></div>
      </div>
    </div>`;

  const vista = { preparado: true, progreso: { estado: "apagado", pasos: [], frase: null }, personajes: [] };

  const quitar = escuchar("servidor.progreso", (p) => {
    if (!el.isConnected) return quitar();
    vista.progreso = p;
    pintarEstado(el, vista);
    if (p.estado === "listo" && !vista.personajes.length) pintarPersonaje(el, vista);
  });

  el.querySelector("[data-probar]").addEventListener("click", () => probar(el));

  const app = await pedir("app.estado");
  vista.preparado = app.preparado;
  if (!app.preparado) {
    el.querySelector("[data-aviso-preparacion]").innerHTML = `
      <div class="fila nota">${estado("aviso", t("estado.pendiente"))}<span>${t("inicio.faltaPermiso")}</span>
        <button class="boton secundario" data-preparar>${t("inicio.terminarPreparacion")}</button></div>`;
    el.querySelector("[data-preparar]").addEventListener("click", () => abrirPreparacion(2));
  }
  pintarEstado(el, vista);
  vista.progreso = await pedir("servidor.estado");
  pintarEstado(el, vista);
  await pintarPersonaje(el, vista);
}

function pintarEstado(el, vista) {
  const p = vista.progreso;
  const clave = ESTADOS_JUEGO[p.estado] ? p.estado : "apagado";
  const e = ESTADOS_JUEGO[clave];
  ponerEstado(clave);

  const grande = el.querySelector("[data-estado]");
  grande.style.setProperty("--color-estado", e.color);
  grande.innerHTML = `${icono(e.icono, e.gira ? "gira" : "")}<h1>${e.palabra}</h1>`;
  // La frase no se repite si ya la dice el paso que falló
  el.querySelector("[data-frase]").textContent = (p.pasos ?? []).some((x) => x.detalle && x.detalle === p.frase) ? "" : (p.frase ?? "");

  const lista = el.querySelector("[data-pasos]");
  lista.hidden = !p.pasos?.length;
  lista.innerHTML = (p.pasos ?? []).map((x, i) => `
    <li class="${x.estado === "curso" ? "actual" : ""} ${x.estado}">
      <span class="numero">${i + 1}</span>${icono(ICONO_PASO[x.clave] ?? "circle-check")}
      <span class="titulo">${texto(x.titulo)}${x.detalle ? `<span class="detalle">${texto(x.detalle)}</span>` : ""}</span>
      ${PALABRA_PASO[x.estado]?.() ?? ""}
    </li>`).join("");

  pintarBotones(el, vista);
  el.querySelector("[data-probar]").disabled = clave === "encendiendo" || clave === "apagando";
}

function pintarBotones(el, vista) {
  const estadoJuego = vista.progreso.estado;
  const b = el.querySelector("[data-botones]");
  const sinPermiso = !vista.preparado;
  const enCuenta = vista.progreso.cuenta != null;
  const botones = [];
  if (estadoJuego === "apagado" || estadoJuego === "listo")
    botones.push(`<button class="boton principal" data-jugar ${sinPermiso ? "disabled" : ""}>${icono("player-play", "chico")}${t("inicio.jugar")}</button>`);
  if (enCuenta) botones.push(`<button class="boton secundario" data-dejar>${icono("power", "chico")}${t("inicio.dejarEncendido")}</button>`);
  if (estadoJuego === "apagado")
    botones.push(`<button class="boton secundario" data-encender ${sinPermiso ? "disabled" : ""}>${icono("power", "chico")}${t("inicio.encender")}</button>`);
  if (estadoJuego === "encendiendo") botones.push(`<button class="boton secundario" data-cancelar>${icono("x", "chico")}${t("comun.cancelar")}</button>`);
  if (estadoJuego === "aviso") botones.push(`<button class="boton principal" data-encender ${sinPermiso ? "disabled" : ""}>${icono("refresh", "chico")}${t("comun.reintentar")}</button>`);
  // Paso 9: «Ver qué pasó» abre la bitácora en el último error (flujo, Inicio).
  if (estadoJuego === "aviso") botones.push(`<button class="boton secundario" data-ver-que-paso>${icono("list-details", "chico")}${t("inicio.verQuePaso")}</button>`);
  if (estadoJuego === "listo" || estadoJuego === "jugando" || estadoJuego === "aviso")
    botones.push(`<button class="boton peligroso" data-apagar>${icono("alert-triangle", "chico")}${t("inicio.apagarTodo")}</button>`);
  if ((estadoJuego === "apagado" || estadoJuego === "listo") && vista.personajes.length)
    botones.push(`<button class="boton secundario" data-cambiar>${icono("user", "chico")}${t("inicio.cambiarPersonaje")}</button>`);
  b.innerHTML = botones.join("");

  b.querySelector("[data-jugar]")?.addEventListener("click", async () => {
    const r = await pedir("servidor.jugar");
    if (!r.ok) aviso("aviso", r.frase);
  });
  b.querySelector("[data-encender]")?.addEventListener("click", async () => {
    const r = await pedir("servidor.encender");
    if (!r.ok) aviso("aviso", r.frase);
  });
  b.querySelector("[data-ver-que-paso]")?.addEventListener("click", () => ir("bitacora", { enError: true }));
  b.querySelector("[data-dejar]")?.addEventListener("click", () => enviar("servidor.dejarEncendido"));
  b.querySelector("[data-cancelar]")?.addEventListener("click", () => enviar("servidor.cancelar"));
  b.querySelector("[data-apagar]")?.addEventListener("click", () => apagarTodo());
  b.querySelector("[data-cambiar]")?.addEventListener("click", async () => {
    if (await hojaPersonaje(vista.personajes, vista.elegido)) pintarPersonaje(el, vista);
  });
}

async function pintarPersonaje(el, vista) {
  const caja = el.querySelector("[data-personaje]");
  const r = await pedir("personajes.leer");
  if (!r.ok) {
    vista.personajes = [];
    caja.innerHTML = r.apagada
      ? `<p class="secundario">${t("inicio.personajeApagada")}</p>`
      : `<div class="fila">${estado("peligro", t("estado.fallo"))}<span class="frase"></span><button class="boton secundario" data-reintentar>${icono("refresh", "chico")}${t("comun.reintentar")}</button></div>`;
    caja.querySelector(".frase") && (caja.querySelector(".frase").textContent = r.frase);
    caja.querySelector("[data-reintentar]")?.addEventListener("click", () => pintarPersonaje(el, vista));
  } else {
    vista.personajes = r.personajes;
    vista.elegido = r.elegido;
    const p = r.personajes.find((x) => x.dbid === r.elegido);
    caja.innerHTML = p ? tarjetaPersonaje(p) : `<p class="vacio">${t("inicio.sinPersonaje")}</p>`;
  }
  pintarBotones(el, vista);
}

async function probar(el) {
  const boton = el.querySelector("[data-probar]");
  const res = el.querySelector("[data-resultado]");
  boton.disabled = true;
  res.innerHTML = `<div class="fila">${icono("loader-2", "gira")}<span>${t("inicio.conectando")}</span></div>`;
  const r = await pedir("servidor.probar");
  boton.disabled = false;
  const datos = [];
  if (r.enControlador) datos.push(t("inicio.prueba.procesos", { enXml: r.enXml, enControlador: r.enControlador }));
  if (r.zona != null) datos.push(r.indexZona != null
    ? t("inicio.prueba.zonaRenglon", { nombre: texto(r.zonaNombre), zona: r.zona, renglon: r.indexZona })
    : t("inicio.prueba.zona", { nombre: texto(r.zonaNombre), zona: r.zona }));
  if (r.encendieron?.length) datos.push(t("inicio.prueba.encendieron", { lista: unir(r.encendieron.map((x) => texto(x).toLowerCase())) }));
  res.innerHTML = `
    <div class="fila">${r.ok ? estado("exito", t("estado.bien")) : estado("aviso", t("estado.revisar"))}<span class="frase"></span></div>
    ${datos.length ? `<ul class="lista-llana">${datos.map((d) => `<li>${icono("arrow-right", "chico")}<span>${d}</span></li>`).join("")}</ul>` : ""}
    ${r.diferencias?.length ? `<ul class="lista-llana diferencias">${r.diferencias.map((d) => `<li>${icono("alert-triangle", "chico")}<span>${texto(d)}</span></li>`).join("")}${r.masDiferencias ? `<li><span>${t("inicio.prueba.masDiferencias", { n: r.masDiferencias })}</span></li>` : ""}</ul>` : ""}`;
  res.querySelector(".frase").textContent = r.frase;
}
