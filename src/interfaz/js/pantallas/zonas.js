import { icono, estado, hoja, aviso } from "../piezas.js";
import { pedir } from "../puente.js";
import { t, numero } from "../idioma.js";

// Zonas (flujo y brief, paso 7): tarjetas de las zonas abiertas y, debajo, un buscador para abrir otra.
// Se refresca cada 3 s mientras la pantalla está a la vista.
const CADA = 3000;
const texto = (s) => String(s ?? "").replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const cifra = (n) => numero(n);
const llano = (s) => String(s).normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase();

// Región y grupo de cada zona (0.7.2): salen de RAServerController.xml (Region y GroupName) y el núcleo manda también
// el lugar de cada pareja en el archivo (ordenGrupo). La lista conserva ese orden y luego va por número.
const porGrupoYNumero = (a, b) => (a.ordenGrupo ?? 0) - (b.ordenGrupo ?? 0) || a.numero - b.numero;
// Encabezado de sección: «Candara › Instancia». Con una región elegida solo se escribe el grupo (la región ya se sabe).
const encabezado = (z, vista, n) => z.grupo
  ? `<span class="nombre-grupo">${!vista.region && z.region ? `<span class="de-region">${texto(z.region)} ›</span> ` : ""}${texto(z.grupo)}</span><span class="cuenta-grupo">${n}</span>`
  : "";
const pasa = (z, vista) => (!vista.region || llano(z.region ?? "") === vista.region) && (!vista.grupo || llano(z.grupo ?? "") === vista.grupo);

const ESTADO_ZONA = {
  abriendo:   () => `<span class="estado acento">${icono("loader-2", "gira")}${t("estado.abriendo")}</span>`,
  abierta:    () => estado("exito", t("estado.abierta")),
  cerrando:   () => `<span class="estado apagado">${icono("loader-2", "gira")}${t("estado.cerrando")}</span>`,
  nocontesta: () => estado("aviso", t("estado.noContesta")),
  fallo:      () => estado("peligro", t("estado.fallo")),
};

export async function mostrar(el, seccion) {
  el.innerHTML = `
    <div class="pila zonas">
      <div class="fila entre">
        <div class="fila">${icono(seccion.icono)}<h1>${t("zonas.titulo")}</h1></div>
        <span class="secundario" data-memoria></span>
      </div>
      <p class="secundario" data-frase></p>
      <div class="filtros" data-filtros>
        <div class="segmentos" role="group" aria-label="${t("zonas.regionAria")}" data-regiones></div>
        <div class="subfiltro" data-subfiltro hidden>
          <span class="rotulo" data-rotulo></span>
          <div class="pestanas" role="group" aria-label="${t("zonas.grupoAria")}" data-grupos></div>
        </div>
      </div>
      <div data-abiertas><div class="fila">${icono("loader-2", "gira")}<span class="secundario">${t("zonas.revisando")}</span></div></div>
      <section class="seccion abrir-zona">
        <h2>${t("zonas.abrirOtra")}</h2>
        <div class="campo buscador">
          <label for="buscar-zona" class="oculto">${t("zonas.buscarLabel")}</label>
          <div class="con-icono">${icono("search")}<input id="buscar-zona" type="text" placeholder="${t("zonas.buscarPlaceholder")}" autocomplete="off"></div>
        </div>
        <ul class="resultados" data-resultados aria-label="${t("zonas.resultadosAria")}"></ul>
      </section>
      <section class="seccion sin-mapa" data-sinmapa hidden></section>
    </div>`;

  const vista = { datos: null, filtro: "", region: "", grupo: "", ocupadas: new Set() };
  const buscar = el.querySelector("#buscar-zona");
  buscar.addEventListener("input", () => { vista.filtro = llano(buscar.value.trim()); pintarResultados(el, vista); });

  el.querySelector("[data-filtros]").addEventListener("click", (e) => {
    const r = e.target.closest("[data-region]");
    if (r) { vista.region = r.dataset.region; vista.grupo = ""; }
    const g = e.target.closest("[data-grupo]");
    if (g) vista.grupo = g.dataset.grupo;
    if (r || g) pintar(el, vista);
  });
  el.querySelector("[data-abiertas]").addEventListener("click", (e) => {
    const b = e.target.closest("[data-cerrar]");
    if (b) cerrar(el, vista, Number(b.dataset.cerrar));
    const r = e.target.closest("[data-reabrir]");
    if (r) abrir(el, vista, Number(r.dataset.reabrir));
    const a = e.target.closest("[data-ajustes]");
    if (a) ajustar(el, vista, Number(a.dataset.ajustes));
  });
  el.querySelector("[data-resultados]").addEventListener("click", (e) => {
    const b = e.target.closest("[data-abrir]");
    if (b) abrir(el, vista, Number(b.dataset.abrir));
    const a = e.target.closest("[data-ajustes]");
    if (a) ajustar(el, vista, Number(a.dataset.ajustes));
  });

  const refrescar = async () => {
    if (!el.isConnected) return;
    vista.datos = await pedir("zonas.leer");
    if (!el.isConnected) return;
    pintar(el, vista);
    setTimeout(refrescar, CADA);
  };
  pintarSinMapa(el.querySelector("[data-sinmapa]"));
  await refrescar();
}

// «Falta el mapa» (6 dic 2026): zonas que la base tiene, con NPC colocados, pero sin mapa (.wdb) que el juego pueda dibujar.
// Se piden una sola vez por visita (la base no cambia cada 3 s). No se pueden abrir: solo se muestran, nada se oculta ni se borra.
async function pintarSinMapa(sec) {
  const r = await pedir("zonas.sinMapa");
  if (!sec.isConnected) return;
  sec.hidden = false;
  sec.innerHTML = `<h2></h2><p class="secundario" data-explica></p><div data-cuerpo></div>`;
  sec.querySelector("h2").textContent = t("zonas.sinMapa.titulo");
  sec.querySelector("[data-explica]").textContent = t("zonas.sinMapa.explica");
  const cuerpo = sec.querySelector("[data-cuerpo]");
  if (!r.ok) { cuerpo.innerHTML = `<p class="nota"></p>`; cuerpo.firstElementChild.textContent = r.apagada ? t("zonas.sinMapa.sinBase") : r.frase ?? ""; return; }
  if (!r.zonas.length) { cuerpo.innerHTML = `<p class="nota"></p>`; cuerpo.firstElementChild.textContent = t("zonas.sinMapa.ninguna"); return; }
  cuerpo.innerHTML = `<ul class="resultados"></ul>${r.vacias ? `<p class="pista" data-vacias></p>` : ""}`;
  cuerpo.querySelector("ul").innerHTML = r.zonas.map((z) => `
    <li class="zona-sin-mapa">
      <span class="numero">${z.numero}</span>
      <span class="nombre">${texto(z.nombre)}<span class="secundario"> · ${texto(t("zonas.sinMapa.npcs", { n: cifra(z.npcs) }))}</span></span>
      <span class="recuadro-falta">${estado("peligro", t("zonas.sinMapa.chip"))}</span>
    </li>`).join("");
  if (r.vacias) cuerpo.querySelector("[data-vacias]").textContent = t("zonas.sinMapa.vacias", { n: cifra(r.vacias) });
}

function pintar(el, vista) {
  const d = vista.datos;
  const memoria = el.querySelector("[data-memoria]");
  const partes = [];
  if (d.megasZonas != null) partes.push(t("zonas.megasZonas", { n: cifra(d.megasZonas) }));
  if (d.megasLibres != null) partes.push(t("zonas.megasLibres", { n: cifra(d.megasLibres) }));
  memoria.textContent = partes.join(" · ");

  const frases = [];
  if (d.frase) frases.push(d.frase);
  else if (d.servidor === "encendido")
    frases.push(d.minutosVacia > 0 ? t("zonas.vaciaCierra", { n: d.minutosVacia }) : t("zonas.vaciaNoCierra"));
  el.querySelector("[data-frase]").textContent = frases.join(" ");

  pintarFiltros(el, vista);
  const caja = el.querySelector("[data-abiertas]");
  const abiertas = (d.abiertas ?? []).filter((z) => pasa(z, vista)).sort(porGrupoYNumero);
  const fuera = (d.abiertas?.length ?? 0) - abiertas.length;
  let html = "";
  for (let k = 0; k < abiertas.length;) {
    let f = k;
    while (f < abiertas.length && (abiertas[f].ordenGrupo ?? 0) === (abiertas[k].ordenGrupo ?? 0)) f++;
    const seccion = abiertas.slice(k, f);
    html += `<section class="seccion-zonas">${seccion[0].grupo ? `<h3 class="titulo-grupo">${encabezado(seccion[0], vista, seccion.length)}</h3>` : ""}
      <div class="rejilla">${seccion.map((z) => tarjeta(z, vista)).join("")}</div></section>`;
    k = f;
  }
  caja.innerHTML = html || `<p class="vacio">${d.abiertas?.length ? t("zonas.ningunaFiltro") : t("zonas.noHay")}</p>`;
  if (fuera > 0) caja.insertAdjacentHTML("beforeend", `<p class="pista">${fuera === 1 ? t("zonas.fueraUna") : t("zonas.fueraVarias", { n: fuera })}</p>`);
  pintarResultados(el, vista);
}

// Filtros en dos niveles (0.7.2). Nivel 1: la región, en una barra de segmentos. Nivel 2: los grupos de ESA región, en pestañas
// más ligeras, sangradas y con una línea que las une a la región; sin región elegida no hay nivel 2 y los grupos salen como encabezados.
function pintarFiltros(el, vista) {
  const todas = vista.datos.todas ?? [];
  const contar = (lista, clave) => {
    const m = new Map();
    for (const z of lista) {
      const k = llano(z[clave] ?? "");
      if (!k) continue;
      const e = m.get(k) ?? { clave: k, nombre: z[clave], n: 0, orden: z.ordenGrupo ?? 0 };
      e.n++; e.orden = Math.min(e.orden, z.ordenGrupo ?? 0); m.set(k, e);
    }
    return [...m.values()].sort((a, b) => a.orden - b.orden);
  };
  const regiones = contar(todas, "region");
  if (vista.region && !regiones.some((r) => r.clave === vista.region)) vista.region = "";
  const deRegion = todas.filter((z) => llano(z.region ?? "") === vista.region);
  const grupos = vista.region ? contar(deRegion, "grupo") : [];
  if (vista.grupo && !grupos.some((g) => g.clave === vista.grupo)) vista.grupo = "";

  const boton = (clase, atributo, clave, nombre, n, activo) =>
    `<button type="button" class="${clase}" data-${atributo}="${texto(clave)}" aria-pressed="${activo}">${texto(nombre)}<span class="cuenta">${n}</span></button>`;
  const poner = (selector, html) => { const c = el.querySelector(selector); if (c.innerHTML !== html) c.innerHTML = html; };
  el.querySelector("[data-filtros]").hidden = regiones.length < 2;
  poner("[data-regiones]", regiones.length > 1
    ? boton("segmento", "region", "", t("zonas.todas"), todas.length, !vista.region) + regiones.map((r) => boton("segmento", "region", r.clave, r.nombre, r.n, vista.region === r.clave)).join("") : "");
  const sub = el.querySelector("[data-subfiltro]");
  sub.hidden = grupos.length < 2;
  const region = regiones.find((r) => r.clave === vista.region);
  const rotulo = el.querySelector("[data-rotulo]");
  const texto2 = region ? t("zonas.gruposDe", { region: region.nombre }) : "";
  if (rotulo.textContent !== texto2) rotulo.textContent = texto2;
  poner("[data-grupos]", grupos.length > 1
    ? boton("pestana", "grupo", "", t("zonas.todos"), deRegion.length, !vista.grupo) + grupos.map((g) => boton("pestana", "grupo", g.clave, g.nombre, g.n, vista.grupo === g.clave)).join("") : "");
}

function tarjeta(z, vista) {
  const ocupada = vista.ocupadas.has(z.numero);
  const jugadores = z.jugadores == null ? `<span class="pista">${t("zonas.sinDato")}</span>` : z.jugadores === 1 ? t("zonas.jugador") : t("zonas.jugadores", { n: cifra(z.jugadores) });
  const megas = z.megas == null ? `<span class="pista">—</span>` : `${cifra(z.megas)} MB`;
  let pie = "";
  if (z.estado === "fallo")
    pie = `<div class="fila">
        <button class="boton secundario" data-reabrir="${z.numero}" ${ocupada ? "disabled" : ""}>${icono("refresh", "chico")}${t("comun.reintentar")}</button>
        <button class="boton secundario" data-cerrar="${z.numero}" ${ocupada ? "disabled" : ""}>${icono("x", "chico")}${t("zonas.quitar")}</button></div>`;
  else if (z.estado !== "cerrando")
    pie = `<div class="fila"><button class="boton secundario" data-ajustes="${z.numero}" aria-label="${texto(t("zonas.aj.botonAria", { nombre: z.nombre }))}">
        ${icono("adjustments-horizontal", "chico")}${t("zonas.aj.boton")}</button>
        <button class="boton ${z.jugadores > 0 ? "peligroso" : "secundario"}" data-cerrar="${z.numero}" ${ocupada ? "disabled" : ""}>
        ${icono(z.jugadores > 0 ? "alert-triangle" : "x", "chico")}${t("comun.cerrar")}</button></div>`;
  return `
    <div class="tarjeta zona ${z.estado}">
      <div class="fila entre"><h3>${texto(z.nombre)}</h3>${ESTADO_ZONA[z.estado]?.() ?? ""}</div>
      <div class="dato">${icono("map-pin", "chico")}<span class="pista">${t("zonas.zona", { n: z.numero })}</span></div>
      <div class="datos">
        <span class="dato">${icono("users", "chico")}<span>${jugadores}</span></span>
        <span class="dato">${icono("server", "chico")}<span>${megas}</span></span>
      </div>
      ${z.cierraEn != null ? `<div class="dato">${icono("clock", "chico")}<span>${t("zonas.seCierraEn", { n: z.cierraEn })}</span></div>` : ""}
      ${z.frase ? `<p class="secundario">${texto(z.frase)}</p>` : ""}
      ${pie}
    </div>`;
}

function pintarResultados(el, vista) {
  const d = vista.datos;
  const lista = el.querySelector("[data-resultados]");
  if (!d) return;
  const abiertas = new Set((d.abiertas ?? []).map((z) => z.numero));
  const f = vista.filtro;
  const todas = (d.todas ?? []).filter((z) => !abiertas.has(z.numero) && pasa(z, vista)
    && (!f || llano(z.nombre).includes(f) || String(z.numero).startsWith(f))).sort(porGrupoYNumero);
  const sePuede = d.servidor === "encendido";
  if (!todas.length) { lista.innerHTML = `<li class="vacio">${f ? t("zonas.sinResultados") : t("zonas.noHayMas")}</li>`; return; }
  const mostradas = todas.slice(0, 40);
  let anterior = null;
  lista.innerHTML = mostradas.map((z) => {
    const k = z.ordenGrupo ?? 0;
    let cab = "";
    if (z.grupo && k !== anterior) {
      anterior = k;
      cab = `<li class="encabezado"><h3 class="titulo-grupo">${encabezado(z, vista, todas.filter((x) => (x.ordenGrupo ?? 0) === k).length)}</h3></li>`;
    }
    return `${cab}
    <li>
      <span class="numero">${z.numero}</span>
      <span class="nombre">${texto(z.nombre)}</span>
      <button class="boton secundario" data-ajustes="${z.numero}" aria-label="${texto(t("zonas.aj.botonAria", { nombre: z.nombre }))}">${icono("adjustments-horizontal", "chico")}${t("zonas.aj.boton")}</button>
      <button class="boton secundario" data-abrir="${z.numero}" ${!sePuede || vista.ocupadas.has(z.numero) ? "disabled" : ""}>${icono("player-play", "chico")}${t("zonas.abrir")}</button>
    </li>`;
  }).join("") + (todas.length > mostradas.length ? `<li class="pista">${t("zonas.masResultados", { n: todas.length - mostradas.length })}</li>` : "");
}

async function abrir(el, vista, numero) {
  vista.ocupadas.add(numero);
  pintar(el, vista);
  const r = await pedir("zonas.abrir", numero);
  vista.ocupadas.delete(numero);
  aviso(r.ok ? "info" : "aviso", r.frase);
  if (el.isConnected) { vista.datos = await pedir("zonas.leer"); pintar(el, vista); }
}

async function cerrar(el, vista, numero, confirmado = false) {
  vista.ocupadas.add(numero);
  pintar(el, vista);
  const r = await pedir("zonas.cerrar", { numero, confirmado });
  vista.ocupadas.delete(numero);
  if (r.pideConfirmar) {
    const nombre = vista.datos.abiertas.find((z) => z.numero === numero)?.nombre ?? t("zonas.zona", { n: numero });
    if (await hoja({ titulo: t("zonas.cerrarNombre", { nombre }), frase: r.frase, confirmar: t("zonas.cerrarZona") })) return cerrar(el, vista, numero, true);
  } else if (!r.ok) aviso("aviso", r.frase);
  if (el.isConnected) { vista.datos = await pedir("zonas.leer"); pintar(el, vista); }
}

// Ajustes de la zona (5 dic 2026): seis claves de los .ini del servidor. Se pueden poner para esta zona sola (Zone_N.ini) o para todas las
// de su tipo (ZoneBase.ini o ZoneDungeon.ini). Gana el primero que tenga la clave: zona, tipo, Global.ini.
async function ajustar(el, vista, numero) {
  const f = await pedir("zonas.ajustes.leer", { numero });
  if (!f.ok) { aviso("aviso", f.frase); return; }
  const nombre = vista.datos?.todas?.find((z) => z.numero === numero)?.nombre ?? vista.datos?.abiertas?.find((z) => z.numero === numero)?.nombre ?? t("zonas.zona", { n: numero });
  const tipoClave = f.tipo === "base" || f.tipo === "mazmorra" ? f.tipo : "otro";
  let alcance = "zona";
  const valorZona = Object.fromEntries(f.valores.map((v) => [v.id, v.efectivo]));
  const valorTipo = Object.fromEntries(f.valores.map((v) => [v.id, v.delTipo ?? 0]));
  const quitar = {};

  const caja = document.createElement("div");
  caja.className = "ajustes-zona";
  caja.innerHTML = `
    <div class="campo">
      <label id="aj-alcance">${t("zonas.aj.alcance.label")}</label>
      <div class="segmentos" role="group" aria-labelledby="aj-alcance">
        <button type="button" class="segmento" data-alcance="zona" aria-pressed="true">${t("zonas.aj.alcance.zona")}</button>
        <button type="button" class="segmento" data-alcance="tipo" aria-pressed="false">${t(`zonas.aj.alcance.${tipoClave}`, { n: f.zonasDelTipo })}</button>
      </div>
      <p class="pista" data-ayuda></p>
    </div>
    <div class="campos" data-campos></div>
    <p class="pista">${t("zonas.aj.nota.sin")}</p>
    ${f.servidorEncendido ? `<div class="fila nota">${estado("aviso", t("aviso.aviso"))}<span class="frase">${t("zonas.aj.aviso.servidor")}</span></div>` : ""}`;

  const origenTexto = (v) => alcance === "zona"
    ? t(`zonas.aj.origen.${v.origen}`, { valor: v.efectivo, archivo: f.archivoTipo })
    : v.delTipo != null ? t("zonas.aj.origen.tipo", { valor: v.delTipo, archivo: f.archivoTipo }) : t("zonas.aj.origen.defecto");

  const pintarCampos = () => {
    caja.querySelector("[data-ayuda]").textContent = alcance === "zona" ? t("zonas.aj.ayuda.zona", { n: numero }) : t("zonas.aj.ayuda.tipo", { archivo: f.archivoTipo, n: f.zonasDelTipo });
    caja.querySelectorAll("[data-alcance]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.alcance === alcance)));
    caja.querySelector("[data-campos]").innerHTML = f.valores.map((v) => {
      const mapa = alcance === "zona" ? valorZona : valorTipo;
      const sacando = alcance === "zona" && quitar[v.id];
      const valor = sacando ? (v.delTipo ?? 0) : mapa[v.id];
      const propias = alcance === "tipo" && v.propiasEnElTipo > 0 ? `<span class="pista">${t("zonas.aj.propias", { n: v.propiasEnElTipo })}</span>` : "";
      const volver = alcance === "zona" && v.origen === "zona"
        ? `<button type="button" class="boton secundario" data-quitar="${v.id}" aria-pressed="${!!quitar[v.id]}">${t("zonas.aj.quitar")}</button>` : "";
      return `<div class="campo">
        <label for="aj-${v.id}">${t(`zonas.aj.campo.${v.id}`)}</label>
        <div class="fila">
          <input id="aj-${v.id}" data-clave="${v.id}" type="number" inputmode="numeric" min="0" max="${v.max}" step="1" value="${valor}" ${sacando ? "disabled" : ""}>
          ${volver}
        </div>
        <span class="pista">${t(`zonas.aj.pista.${v.id}`)}</span>
        <span class="pista origen">${sacando ? t("zonas.aj.quitando") : origenTexto(v)}</span>
        ${propias}
      </div>`;
    }).join("");
  };

  caja.addEventListener("click", (e) => {
    const a = e.target.closest("[data-alcance]");
    if (a && a.dataset.alcance !== alcance) { alcance = a.dataset.alcance; pintarCampos(); return; }
    const q = e.target.closest("[data-quitar]");
    if (q) { quitar[q.dataset.quitar] = !quitar[q.dataset.quitar]; pintarCampos(); }
  });
  caja.addEventListener("input", (e) => {
    const c = e.target.closest("[data-clave]");
    if (c) (alcance === "zona" ? valorZona : valorTipo)[c.dataset.clave] = c.value;
  });
  pintarCampos();

  const si = await hoja({
    titulo: t("zonas.aj.titulo", { nombre }),
    frase: t("zonas.aj.explica"),
    confirmar: t("zonas.aj.guardar"),
    tipo: "principal",
    ancha: true,
    contenido: caja,
  });
  if (!si) return;

  // Entero dentro del rango; si lo escrito no es un número, se deja el valor de antes.
  const limpio = (texto, v, antes) => {
    const n = Math.round(Number(texto));
    return Number.isFinite(n) && String(texto).trim() !== "" ? Math.min(v.max, Math.max(0, n)) : antes;
  };
  const valores = {};
  for (const v of f.valores) {
    if (alcance === "zona") {
      if (quitar[v.id]) valores[v.id] = null;
      else { const n = limpio(valorZona[v.id], v, v.efectivo); if (n !== v.efectivo) valores[v.id] = n; }
    } else {
      const antes = v.delTipo ?? 0, n = limpio(valorTipo[v.id], v, antes);
      if (n !== antes) valores[v.id] = n;
    }
  }
  if (!Object.keys(valores).length) { aviso("info", t("zonas.aj.sinCambios")); return; }
  const r = await pedir("zonas.ajustes.guardar", { numero, alcance, valores });
  aviso(r.ok ? "exito" : "peligro", r.frase);
}
