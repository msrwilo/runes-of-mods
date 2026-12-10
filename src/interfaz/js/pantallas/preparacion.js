import { icono, estado, aviso } from "../piezas.js";
import { pedir, escuchar, enviar } from "../puente.js";
import { rejillaPersonajes } from "../personajes.js";
import { t } from "../idioma.js";

// Preparación de la primera vez (flujo, «Primera vez»): cuatro pasos, columna de 640 px sin menú.
const PASOS = [
  { id: "juego", get titulo() { return t("prep.pasoJuego"); }, icono: "folder" },
  { id: "base", get titulo() { return t("prep.pasoBase"); }, icono: "database" },
  { id: "permiso", get titulo() { return t("prep.pasoPermiso"); }, icono: "shield-check" },
  { id: "personaje", get titulo() { return t("prep.pasoPersonaje"); }, icono: "user" },
];

const ESTADO_PASO = {
  listo:   () => estado("exito", t("estado.listo")),
  ahora:   () => `<span class="estado acento">${icono("arrow-right")}${t("estado.ahora")}</span>`,
  espera:  () => `<span class="estado apagado">${icono("clock")}${t("estado.enEspera")}</span>`,
  fallo:   () => estado("peligro", t("estado.fallo")),
  pendiente: () => estado("aviso", t("estado.pendiente")),
};

export function mostrar(el, { alTerminar, inicial = 0, carpeta = "E:\\Games\\ROM" }) {
  const datos = { carpeta, piezasBien: false, baseBien: false, personajes: [], elegido: null, cuantos: 0 };
  const resultado = PASOS.map(() => "espera");
  let actual = inicial;
  for (let i = 0; i < inicial; i++) resultado[i] = "listo";

  el.innerHTML = `
    <div class="columna">
      <div class="pila">
        <h1>${t("prep.titulo")}</h1>
        <p class="secundario">${t("prep.explica")}</p>
      </div>
      <ol class="pasos" aria-label="${t("prep.pasosAria")}"></ol>
      <section class="paso pila" aria-live="polite"></section>
      <div class="acciones-pie">
        <button class="boton secundario" data-atras>${icono("arrow-left", "chico")}${t("prep.atras")}</button>
        <span class="espacio"></span>
        <span data-extra></span>
        <button class="boton principal" data-siguiente></button>
      </div>
    </div>`;
  const lista = el.querySelector(".pasos");
  const caja = el.querySelector(".paso");
  const atras = el.querySelector("[data-atras]");
  const siguiente = el.querySelector("[data-siguiente]");
  const extra = el.querySelector("[data-extra]");

  const pintarLista = () => {
    lista.innerHTML = PASOS.map((p, i) => `
      <li class="${i === actual ? "actual" : ""}">
        <span class="numero">${i + 1}</span>${icono(p.icono)}<span class="titulo">${p.titulo}</span>
        ${ESTADO_PASO[i === actual && resultado[i] === "espera" ? "ahora" : resultado[i]]()}
      </li>`).join("");
  };

  const boton = (texto, iconoNombre, habilitado = true) => {
    siguiente.innerHTML = (iconoNombre ? icono(iconoNombre, "chico") : "") + `<span></span>`;
    siguiente.querySelector("span").textContent = texto;
    siguiente.disabled = !habilitado;
  };

  const ir = (i) => {
    actual = i;
    delete siguiente.dataset.permiso;
    atras.hidden = i === 0;
    extra.innerHTML = "";
    pintarLista();
    PANTALLAS[PASOS[i].id]();
  };

  const PANTALLAS = {
    // Paso 1: la carpeta del juego
    async juego() {
      boton(t("prep.siguiente"), "arrow-right", false);
      caja.innerHTML = `<h2>${t("prep.pasoJuego")}</h2><p class="secundario">${t("prep.buscandoJuego")}</p>`;
      pintarPiezas(await pedir("preparacion.revisarCarpeta", datos.carpeta));
    },

    // Paso 2: la base de datos
    async base() {
      boton(t("prep.siguiente"), "arrow-right", false);
      caja.innerHTML = `
        <h2>${t("prep.pasoBase")}</h2>
        <div class="fila">${icono("loader-2", "gira")}<span>${t("prep.conectando")}</span></div>`;
      const r = await pedir("preparacion.baseDeDatos");
      if (r.ok) {
        resultado[1] = "listo"; datos.baseBien = true; datos.cuantos = r.personajes;
        caja.innerHTML = `
          <h2>${t("prep.pasoBase")}</h2>
          <div class="fila">${estado("exito", t("estado.lista"))}<span>${r.personajes === 1 ? t("prep.encontreUno") : t("prep.encontreVarios", { n: r.personajes })}</span></div>`;
        boton(t("prep.siguiente"), "arrow-right");
      } else {
        resultado[1] = "fallo";
        caja.innerHTML = `
          <h2>${t("prep.pasoBase")}</h2>
          <div class="fila">${estado("peligro", t("estado.fallo"))}<span class="frase"></span></div>
          <p class="secundario">${r.apagada ? t("prep.baseApagada") : t("prep.baseDetalle")}</p>`;
        caja.querySelector(".frase").textContent = r.frase;
        boton(t("comun.reintentar"), "refresh");
      }
      pintarLista();
    },

    // Paso 3: el permiso (TRD, Permisos). Windows pide confirmación una vez.
    async permiso() {
      const e = await pedir("permiso.estado");
      const yaTiene = e.disponible && e.tienePermiso && e.preparado;
      caja.innerHTML = `
        <h2>${t("prep.permisoTitulo")}</h2>
        <p>${t("prep.permisoIntro")}</p>
        <ul class="lista-llana">
          <li>${icono("database", "chico")}${t("prep.permiso1")}</li>
          <li>${icono("power", "chico")}${t("prep.permiso2")}</li>
          <li>${icono("shield-check", "chico")}${t("prep.permiso3")}</li>
        </ul>
        <p class="secundario">${t("prep.permisoNota")}</p>
        <div data-resultado></div>`;
      const res = caja.querySelector("[data-resultado]");
      if (yaTiene) {
        resultado[2] = "listo";
        res.innerHTML = `<div class="fila">${estado("exito", t("estado.listo"))}<span>${t("prep.yaTienes")}</span></div>`;
        boton(t("prep.siguiente"), "arrow-right");
      } else {
        resultado[2] = resultado[2] === "fallo" ? "fallo" : "espera";
        boton(t("prep.darPermiso"), "shield-check");
        siguiente.dataset.permiso = "1";
      }
      pintarLista();
    },

    // Paso 4: el personaje
    async personaje() {
      boton(t("prep.terminar"), "circle-check", false);
      caja.innerHTML = `<h2>${t("prep.pasoPersonaje")}</h2><div class="fila">${icono("loader-2", "gira")}<span>${t("prep.leyendoPersonajes")}</span></div>`;
      const r = await pedir("personajes.leer");
      if (!r.ok) {
        caja.innerHTML = `<h2>${t("prep.pasoPersonaje")}</h2><div class="fila">${estado("peligro", t("estado.fallo"))}<span class="frase"></span></div>`;
        caja.querySelector(".frase").textContent = r.frase;
        boton(t("comun.reintentar"), "refresh");
        siguiente.dataset.reintentar = "1";
        return;
      }
      delete siguiente.dataset.reintentar;
      datos.personajes = r.personajes;
      datos.elegido = r.elegido ?? r.personajes[0]?.dbid ?? null;
      if (r.personajes.length === 0) {
        caja.innerHTML = `<h2>${t("prep.pasoPersonaje")}</h2><p class="vacio">${t("prep.sinPersonajes")}</p>`;
        boton(t("prep.terminar"), "circle-check");
        return;
      }
      caja.innerHTML = `<h2>${t("prep.pasoPersonaje")}</h2><p class="secundario">${t("prep.eligeConQuien")}</p><div data-rejilla></div>`;
      rejillaPersonajes(caja.querySelector("[data-rejilla]"), r.personajes, datos.elegido, (d) => { datos.elegido = d; });
      boton(t("prep.terminar"), "circle-check");
    },
  };

  function pintarPiezas(r) {
    datos.carpeta = r.carpeta;
    datos.piezasBien = r.completa;
    resultado[0] = r.completa ? "listo" : "fallo";
    caja.innerHTML = `
      <h2>${t("prep.pasoJuego")}</h2>
      <div class="ruta">${icono("folder", "chico")}<span class="valor"></span></div>
      <ul class="piezas">${r.piezas.map((p) => `<li>${p.encontrada ? estado("exito", t("estado.esta")) : estado("peligro", t("estado.falta"))}<span>${p.nombre}</span></li>`).join("")}</ul>
      ${r.completa ? "" : `<p class="secundario">${t("prep.carpetaIncompleta")}</p>`}`;
    caja.querySelector(".ruta .valor").textContent = r.carpeta;
    extra.innerHTML = `<button class="boton secundario" data-carpeta>${icono("folder", "chico")}${t("ajustes.carpeta.elegir")}</button>`;
    boton(t("prep.siguiente"), "arrow-right", r.completa);
    pintarLista();
  }

  // La carpeta elegida en el diálogo de Windows llega como respuesta a «revisarCarpeta».
  const quitar = escuchar("preparacion.revisarCarpeta", (r) => { if (PASOS[actual].id === "juego") pintarPiezas(r); });

  el.addEventListener("click", (e) => {
    if (e.target.closest("[data-carpeta]")) pedirCarpeta();
  });
  const pedirCarpeta = () => enviar("preparacion.elegirCarpeta");

  atras.addEventListener("click", () => ir(Math.max(0, actual - 1)));
  siguiente.addEventListener("click", async () => {
    const id = PASOS[actual].id;
    if (id === "base" && !datos.baseBien) return PANTALLAS.base();
    if (id === "personaje" && siguiente.dataset.reintentar) return PANTALLAS.personaje();
    if (id === "permiso" && siguiente.dataset.permiso) {
      siguiente.disabled = true;
      const res = caja.querySelector("[data-resultado]");
      res.innerHTML = `<div class="fila">${icono("loader-2", "gira")}<span>${t("prep.esperandoWindows")}</span></div>`;
      const r = await pedir("permiso.dar");
      if (r.ok) {
        delete siguiente.dataset.permiso;
        resultado[2] = "listo";
        res.innerHTML = `<div class="fila">${estado("exito", t("estado.listo"))}<span class="frase"></span></div>`;
        boton(t("prep.siguiente"), "arrow-right");
      } else {
        resultado[2] = r.cancelado ? "pendiente" : "fallo";
        res.innerHTML = `<div class="fila">${r.cancelado ? estado("aviso", t("estado.sinPermiso")) : estado("peligro", t("estado.fallo"))}<span class="frase"></span></div>`;
        boton(t("prep.darPermiso"), "shield-check");
      }
      res.querySelector(".frase").textContent = r.frase;
      pintarLista();
      return;
    }
    if (id === "juego") resultado[0] = "listo";
    if (actual < PASOS.length - 1) return ir(actual + 1);

    // Terminar
    siguiente.disabled = true;
    const r = await pedir("preparacion.guardar", { carpeta: datos.carpeta, personajeDBID: datos.elegido });
    if (!r.ok) { aviso("peligro", r.frase ?? t("prep.noSeGuardo")); siguiente.disabled = false; return; }
    resultado[3] = "listo";
    quitar();
    aviso("exito", t("prep.listoFinal"));
    alTerminar();
  });

  ir(actual);
}
