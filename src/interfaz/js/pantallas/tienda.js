import { icono, estado, hoja, aviso, selector } from "../piezas.js";
import { pedir } from "../puente.js";
import { t, numero } from "../idioma.js";
import { ir } from "../app.js";

// Tienda (M6): como la tienda del juego. Categorías a la izquierda (con su conteo), cuadrícula de artículos al centro
// (nombre y precio) con buscador y Vigentes/Quitados, y el detalle a la derecha (cambiar precio, quitar, volver a poner).
// Un solo botón «Agregar objeto» abre la hoja de tres pasos. El núcleo valida y respalda la base antes de escribir;
// aquí solo se pide, se confirma y se muestra.
const POR_PAGINA = 50;
const PRECIO_MAXIMO = 999999;

/** Nombre de la categoría tal como lo manda el núcleo («Mejora de equipo › Armas (gemas astrales) › Taladros»). Sin nombre: sus números. */
const rutas = new Map();
const textoCategoria = (c) => rutas.get(c.join("|")) ?? c.filter((n) => n >= 0).join(" · ");
const claveCategoria = (c) => c.join("|");
const num = (s) => (/^\d{1,7}$/.test(s.trim()) ? parseInt(s, 10) : s.trim() === "" ? 0 : NaN);

export async function mostrar(el, seccion) {
  el.innerHTML = `
    <div class="pila tienda">
      <div class="fila entre">
        <div class="fila">${icono(seccion.icono)}<h1></h1></div>
        <span class="secundario" data-cuantos></span>
      </div>
      <p class="secundario" data-explica></p>
      <div class="fila herramientas" data-herramientas>
        <div class="campo buscador">
          <label for="buscar-tienda" class="oculto" data-etiqueta></label>
          <div class="con-icono">${icono("search")}<input id="buscar-tienda" type="text" autocomplete="off"></div>
        </div>
        <div class="segmentos" role="group" data-segmentos>
          <button class="segmento" data-vista="vigentes" aria-pressed="true"></button>
          <button class="segmento" data-vista="quitados" aria-pressed="false"></button>
        </div>
        <div class="segmentos" role="group" data-monedas>
          <button class="segmento" data-moneda="0" aria-pressed="true"></button>
          <button class="segmento" data-moneda="1" aria-pressed="false"></button>
          <button class="segmento" data-moneda="2" aria-pressed="false"></button>
          <button class="segmento" data-moneda="3" aria-pressed="false"></button>
        </div>
        <button class="boton principal" data-agregar>${icono("plus", "chico")}<span></span></button>
      </div>
      <div data-lista><div class="fila">${icono("loader-2", "gira")}<span class="secundario"></span></div></div>
    </div>`;
  const $ = (s) => el.querySelector(s);
  $("h1").textContent = t("tienda.titulo");
  $("[data-explica]").textContent = t("tienda.explica");
  $("[data-etiqueta]").textContent = t("tienda.buscar.label");
  $("#buscar-tienda").placeholder = t("tienda.buscar.placeholder");
  $("[data-segmentos]").setAttribute("aria-label", t("tienda.segmentos.aria"));
  $('[data-vista="vigentes"]').textContent = t("tienda.segmento.vigentes");
  $('[data-vista="quitados"]').textContent = t("tienda.segmento.quitados");
  $("[data-monedas]").setAttribute("aria-label", t("tienda.moneda.aria"));
  ["todas", "diamantes", "bonificacion", "gratis"].forEach((k, i) => { $(`[data-moneda="${i}"]`).textContent = t(`tienda.moneda.${k}`); });
  $("[data-agregar] span").textContent = t("tienda.agregar");
  $("[data-lista] .secundario").textContent = t("comun.revisando");

  // categoria: null (todas), [tipo] (un grupo) o [tipo, sub, sub2] (una categoría). seleccionado: GUID del artículo abierto.
  const vista = {
    quitados: false, texto: "", categoria: null, articulos: [], total: 0, categorias: [], seleccionado: null,
    moneda: 0, editando: false, editandoCats: false, propias: new Map(), cargando: false, pendiente: null, espera: null, iconos: new Map(), pidiendo: new Set(),
  };
  const acciones = { elegir, cambiarCategoria, masResultados: () => cargar(vista.articulos.length), accionar, editar, guardarPrecio, mover, nombrar, editarCats, llenar };

  /** masDesde 0 = otra vez desde el principio; mantener = recarga sin perder los artículos ya mostrados (tras un cambio). */
  async function cargar(masDesde = 0, mantener = false) {
    if (vista.cargando) { vista.pendiente = [masDesde, mantener]; return; }
    vista.cargando = true;
    const cuantos = mantener ? Math.max(POR_PAGINA, vista.articulos.length) : POR_PAGINA;
    const r = await pedir("tienda.leer", { texto: vista.texto, quitados: vista.quitados, desde: masDesde, cuantos, categoria: vista.categoria ?? undefined, moneda: vista.moneda });
    vista.cargando = false;
    if (!el.isConnected) return;
    if (vista.pendiente) { const [d, m] = vista.pendiente; vista.pendiente = null; return cargar(d, m); }
    if (!r.ok) return pintarError(el, r);
    vista.articulos = masDesde === 0 ? r.articulos : vista.articulos.concat(r.articulos);
    vista.total = r.total;
    vista.propias = new Map((r.propias ?? []).map((p) => [p.clave, p.nombre]));
    vista.categorias = conPropias(r.categorias, vista.propias);
    for (const c of vista.categorias) rutas.set(claveCategoria(c.categoria), c.ruta);
    if (!vista.articulos.some((a) => a.guid === vista.seleccionado)) { vista.seleccionado = null; vista.editando = false; }
    pintar(el, vista, acciones);
    cargarIconos();
  }

  /** Las imágenes de los objetos llegan después de la lista (el núcleo las lee de los archivos del juego); mientras, va el icono general. */
  async function cargarIconos() {
    const nuevos = [...new Set(vista.articulos.map((a) => a.objeto))].filter((id) => !vista.iconos.has(id) && !vista.pidiendo.has(id));
    for (let i = 0; i < nuevos.length; i += 100) {
      const lote = nuevos.slice(i, i + 100);
      for (const id of lote) vista.pidiendo.add(id);
      const r = await pedir("tienda.iconos", { objetos: lote });
      for (const id of lote) { vista.pidiendo.delete(id); vista.iconos.set(id, r.ok ? r.iconos?.[id] ?? null : null); }
      if (!el.isConnected) return;
      ponerIconos(el, vista.iconos);
    }
  }

  function elegir(a) {
    vista.seleccionado = a.guid;
    vista.editando = false;
    pintar(el, vista, acciones);
  }

  function cambiarCategoria(c) {
    vista.categoria = c;
    vista.seleccionado = null;
    vista.editando = false;
    cargar(0);
  }

  function editar(si) {
    vista.editando = si;
    pintar(el, vista, acciones);
    if (si) el.querySelector("#p-dia")?.focus();
  }

  async function guardarPrecio(a, precios) {
    const r = await pedir("tienda.cambiarPrecio", { guid: a.guid, diamantes: precios.diamantes, bonificacion: precios.bonificacion, gratis: precios.gratis });
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) { vista.editando = false; cargar(0, true); }
    return r.ok;
  }

  /** Arrastrar un artículo a una categoría de la izquierda: se confirma y el núcleo cambia sus tres columnas SellType (con respaldo). */
  async function mover(guid, destino) {
    const a = vista.articulos.find((x) => x.guid === guid);
    if (!a || claveCategoria(a.categoria) === claveCategoria(destino)) return;
    const si = await hoja({
      titulo: t("tienda.mover.titulo"),
      frase: t("tienda.mover.frase", { nombre: a.nombre, ruta: textoCategoria(destino) }) + " " + t("tienda.respaldoNota"),
      confirmar: t("tienda.mover.confirmar"),
      tipo: "principal",
    });
    if (!si) return;
    const r = await pedir("tienda.mover", { guid, categoria: destino });
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) cargar(0, true);
  }

  /** Tienda sin ningún artículo (la base original viene así): se llena con los del juego. */
  async function llenar() {
    const si = await hoja({ titulo: t("tienda.llenar.titulo"), frase: t("tienda.llenar.frase") + " " + t("tienda.respaldoNota"), confirmar: t("tienda.llenar.boton"), tipo: "principal" });
    if (!si) return;
    const r = await pedir("tienda.llenar");
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) cargar(0);
  }

  /** Nombre propio de una categoría; vacío = el de siempre (o quitar la categoría nueva). */
  async function nombrar(clave, nombre) {
    const r = await pedir("tienda.nombrarCategoria", { clave, nombre });
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) cargar(0, true);
  }

  function editarCats(si) {
    vista.editandoCats = si;
    pintar(el, vista, acciones);
  }

  async function accionar(a) {
    const quitar = !vista.quitados;
    const si = await hoja({
      titulo: t(quitar ? "tienda.quitar.titulo" : "tienda.volver.titulo"),
      frase: t(quitar ? "tienda.quitar.frase" : "tienda.volver.frase", { nombre: a.nombre }) + " " + t("tienda.respaldoNota"),
      confirmar: t(quitar ? "tienda.quitar.confirmar" : "tienda.volver.confirmar"),
      tipo: quitar ? "peligroso" : "principal",
    });
    if (!si) return;
    const r = await pedir(quitar ? "tienda.quitar" : "tienda.restaurar", { guid: a.guid });
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) cargar(0, true);
  }

  $("#buscar-tienda").addEventListener("input", (e) => {
    clearTimeout(vista.espera);
    vista.espera = setTimeout(() => { vista.texto = e.target.value.trim(); cargar(0); }, 300);
  });
  $("[data-monedas]").addEventListener("click", (e) => {
    const b = e.target.closest("[data-moneda]");
    if (!b) return;
    vista.moneda = Number(b.dataset.moneda);
    vista.seleccionado = null;
    for (const s of el.querySelectorAll("[data-moneda]")) s.setAttribute("aria-pressed", String(s === b));
    cargar(0);
  });
  $("[data-segmentos]").addEventListener("click", (e) => {
    const b = e.target.closest("[data-vista]");
    if (!b) return;
    vista.quitados = b.dataset.vista === "quitados";
    vista.seleccionado = null;
    vista.editando = false;
    for (const s of el.querySelectorAll("[data-vista]")) s.setAttribute("aria-pressed", String(s === b));
    cargar(0);
  });
  $("[data-agregar]").addEventListener("click", async () => {
    const c = vista.categoria?.length === 3 ? claveCategoria(vista.categoria) : null;
    if (await dialogoAgregar(vista.categorias, c)) cargar(0, true);
  });
  cargar(0);
}

const claveNombre = (c) => c.filter((n) => n >= 0).join(".");

/**
 * Las categorías de la base y, además, las nuevas que hizo quien usa la app (todavía sin artículos), para que se puedan
 * nombrar y recibir artículos arrastrados. Los nombres propios ya vienen puestos por el núcleo en las de la base.
 */
function conPropias(categorias, propias) {
  const lista = categorias.map((c) => ({ ...c }));
  const hay = new Set(lista.map((c) => claveNombre(c.categoria)));
  const grupos = new Set(lista.map((c) => c.categoria[0]));
  const nombreDe = (clave, def) => propias.get(clave) ?? lista.find((c) => claveNombre(c.categoria).startsWith(clave + ".") || claveNombre(c.categoria) === clave)?.[def] ?? clave;
  for (const [clave] of [...propias].sort(([a], [b]) => a.localeCompare(b, "en", { numeric: true }))) {
    if (hay.has(clave)) continue;
    const p = clave.split(".").map(Number);
    if (p.length === 1) {
      if (grupos.has(p[0])) continue;
      lista.push({ categoria: [p[0], -1, -1], cuantos: 0, quitados: 0, enJuego: 0, grupo: propias.get(clave), sub: null, hoja: null, ruta: propias.get(clave), nueva: true, soloGrupo: true });
      grupos.add(p[0]);
      continue;
    }
    const grupo = nombreDe(String(p[0]), "grupo");
    const sub = p.length >= 2 ? (p.length === 2 ? propias.get(clave) : nombreDe(`${p[0]}.${p[1]}`, "sub")) : null;
    const hojaN = p.length === 3 ? propias.get(clave) : null;
    lista.push({ categoria: [p[0], p[1], p.length === 3 ? p[2] : -1], cuantos: 0, quitados: 0, enJuego: 0, grupo, sub, hoja: hojaN, ruta: [grupo, sub, hojaN].filter(Boolean).join(" › "), nueva: true });
    hay.add(clave);
  }
  lista.sort((a, b) => a.categoria[0] - b.categoria[0] || a.categoria[1] - b.categoria[1] || a.categoria[2] - b.categoria[2]);
  return lista;
}

/** Siguiente número libre debajo de una clave («» = grupo nuevo). */
function siguienteLibre(categorias, padre) {
  const nivel = padre ? padre.split(".").length : 0;
  const usados = categorias.map((c) => c.categoria).filter((c) => !padre || claveNombre(c.slice(0, nivel)) === padre).map((c) => c[nivel]).filter((n) => n > 0);
  return Math.max(0, ...usados) + 1;
}

function pintarError(el, r) {
  const lista = el.querySelector("[data-lista]");
  el.querySelector("[data-cuantos]").textContent = "";
  el.querySelector("[data-herramientas]").hidden = true;
  lista.innerHTML = `
    <div class="vacio pila centro">
      ${icono(r.apagada ? "power" : "alert-triangle", "grande")}
      <h2></h2>
      <p class="secundario"></p>
      <div class="fila centro"></div>
    </div>`;
  lista.querySelector("h2").textContent = r.apagada ? t("tienda.apagada.titulo") : t("bitacora.error");
  lista.querySelector("p").textContent = r.apagada ? t("tienda.apagada.explica") : r.frase ?? "";
  const b = document.createElement("button");
  b.className = "boton secundario";
  b.textContent = r.apagada ? t("tienda.irInicio") : t("inicio.verQuePaso");
  b.addEventListener("click", () => ir(r.apagada ? "inicio" : "bitacora", r.apagada ? {} : { enError: true }));
  lista.querySelector(".fila").append(b);
}

/** Los precios con dato, como textos sueltos: «10 diamantes», «280 de bonificación»… */
function precios(a) {
  const p = [];
  if (a.diamantes > 0) p.push(t("tienda.precio.dia", { n: numero(a.diamantes) }));
  if (a.bonificacion > 0) p.push(t("tienda.precio.bon", { n: numero(a.bonificacion) }));
  if (a.gratis > 0) p.push(t("tienda.precio.gratisN", { n: numero(a.gratis) }));
  return p;
}

const coincide = (c, filtro) => !filtro || filtro.every((n, i) => c[i] === n);
const cuentaDe = (c, quitados) => (quitados ? c.quitados ?? 0 : c.cuantos);

function pintar(el, vista, acciones) {
  el.querySelector("[data-herramientas]").hidden = false;
  el.querySelector("[data-cuantos]").textContent = vista.total === 1 ? t("tienda.uno") : t("tienda.cuantos", { n: numero(vista.total) });
  const lista = el.querySelector("[data-lista]");
  if (!lista.querySelector(".tienda-cuerpo")) {
    lista.innerHTML = `
      <div class="tienda-cuerpo">
        <nav class="tienda-categorias" data-categorias></nav>
        <div class="tienda-centro" data-centro></div>
        <aside class="tienda-detalle" data-detalle></aside>
      </div>`;
    lista.querySelector("[data-categorias]").setAttribute("aria-label", t("tienda.categorias.aria"));
  }
  pintarCategorias(lista.querySelector("[data-categorias]"), vista, acciones);
  pintarCentro(lista.querySelector("[data-centro]"), vista, acciones);
  pintarDetalle(lista.querySelector("[data-detalle]"), vista, acciones);
  ponerIconos(lista, vista.iconos);
}

/** Cambia el icono general por la imagen del objeto en las cartas y el detalle que ya la tienen. */
function ponerIconos(raiz, iconos) {
  for (const marco of raiz.querySelectorAll(".marco-icono[data-obj]")) {
    const url = iconos.get(Number(marco.dataset.obj));
    if (!url || marco.querySelector("img")) continue;
    const img = document.createElement("img");
    img.src = url;
    img.alt = "";
    img.width = 64; img.height = 64;
    marco.replaceChildren(img);
  }
}

/**
 * Un renglón del árbol. extra: { oculta (no sale en el juego), clave (para renombrar), nueva y vacia (se puede quitar),
 * destino (las tres columnas a donde se puede soltar un artículo) }.
 */
function botonCategoria(texto, cuenta, filtro, vista, acciones, hija = false, extra = {}) {
  const b = document.createElement("button");
  b.type = "button";
  b.className = "cat-boton" + (hija ? " hija" : "") + (extra.oculta ? " oculta-juego" : "");
  const activa = filtro === null ? vista.categoria === null : vista.categoria !== null && claveCategoria(vista.categoria) === claveCategoria(filtro);
  b.setAttribute("aria-pressed", String(activa));
  b.innerHTML = `<span class="nombre-cat" data-n></span><span class="cuenta" data-c></span>`;
  b.querySelector("[data-n]").textContent = texto;
  b.querySelector("[data-c]").textContent = numero(cuenta);
  if (extra.oculta) {
    b.title = t("tienda.juego.categoriaOculta");
    b.querySelector("[data-n]").insertAdjacentHTML("afterend", `<span class="marca-oculta" aria-label="${t("tienda.juego.noSale")}">${icono("eye-off", "chico")}</span>`);
  }
  b.addEventListener("click", () => acciones.cambiarCategoria(filtro));
  if (extra.destino && !vista.quitados) {
    b.addEventListener("dragover", (e) => { if (e.dataTransfer.types.includes("text/rom-guid")) { e.preventDefault(); b.classList.add("soltar"); } });
    b.addEventListener("dragleave", () => b.classList.remove("soltar"));
    b.addEventListener("drop", (e) => {
      e.preventDefault();
      b.classList.remove("soltar");
      const guid = Number(e.dataTransfer.getData("text/rom-guid"));
      if (guid > 0) acciones.mover(guid, extra.destino);
    });
  }
  if (!vista.editandoCats || !extra.clave) return b;
  // Modo edición: el renglón lleva lápiz (renombrar) y, si es nueva y vacía, bote (quitar).
  const fila = document.createElement("div");
  fila.className = "cat-fila" + (hija ? " hija" : "");
  fila.append(b);
  const lapiz = document.createElement("button");
  lapiz.type = "button";
  lapiz.className = "boton icono-solo";
  lapiz.innerHTML = icono("pencil", "chico");
  lapiz.setAttribute("aria-label", t("tienda.cat.renombrar", { nombre: texto }));
  lapiz.title = t("tienda.cat.renombrar", { nombre: texto });
  lapiz.addEventListener("click", () => campoNombre(fila, b, texto, extra.clave, acciones));
  fila.append(lapiz);
  if (vista.propias.has(extra.clave) && !(extra.nueva && extra.vacia)) {
    const deshacer = document.createElement("button");
    deshacer.type = "button";
    deshacer.className = "boton icono-solo";
    deshacer.innerHTML = icono("arrow-back-up", "chico");
    deshacer.setAttribute("aria-label", t("tienda.cat.original"));
    deshacer.title = t("tienda.cat.original");
    deshacer.addEventListener("click", () => acciones.nombrar(extra.clave, ""));
    fila.append(deshacer);
  }
  if (extra.nueva && extra.vacia) {
    const bote = document.createElement("button");
    bote.type = "button";
    bote.className = "boton icono-solo peligro";
    bote.innerHTML = icono("trash", "chico");
    bote.setAttribute("aria-label", t("tienda.cat.quitar", { nombre: texto }));
    bote.title = t("tienda.cat.quitar", { nombre: texto });
    bote.addEventListener("click", async () => {
      if (await hoja({ titulo: t("tienda.cat.quitar", { nombre: texto }), frase: t("tienda.cat.quitarFrase"), confirmar: t("tienda.cat.quitarConfirmar"), tipo: "peligroso" }))
        acciones.nombrar(extra.clave, "");
    });
    fila.append(bote);
  }
  return fila;
}

/** Cambia el renglón por un campo de texto: Intro guarda, Esc deja todo como estaba. */
function campoNombre(fila, boton, texto, clave, acciones) {
  const input = document.createElement("input");
  input.type = "text";
  input.className = "campo-cat";
  input.maxLength = 60;
  input.value = texto;
  input.setAttribute("aria-label", t("tienda.cat.nombreNuevo"));
  boton.replaceWith(input);
  input.focus();
  input.select();
  let hecho = false;
  const terminar = (guardar) => {
    if (hecho) return;
    hecho = true;
    const v = input.value.trim();
    input.replaceWith(boton);
    if (guardar && v && v !== texto) acciones.nombrar(clave, v);
  };
  input.addEventListener("keydown", (e) => { if (e.key === "Enter") terminar(true); if (e.key === "Escape") terminar(false); });
  input.addEventListener("blur", () => terminar(true));
}

/** El juego solo muestra lo que su servidor manda: categoría con artículos vigentes pero ninguno visible = no sale. */
const ocultaEnJuego = (lista) => {
  const vigentes = lista.reduce((s, c) => s + c.cuantos, 0);
  return vigentes > 0 && lista.every((c) => c.enJuego === 0 || c.cuantos === 0);
};

function pintarCategorias(nav, vista, acciones) {
  nav.innerHTML = `<div class="fila entre cat-cabeza"><h2></h2><button type="button" class="boton icono-solo" data-editar-cats></button></div>`;
  nav.querySelector("h2").textContent = t("tienda.categorias.titulo");
  const lapiz = nav.querySelector("[data-editar-cats]");
  lapiz.innerHTML = icono(vista.editandoCats ? "check" : "pencil", "chico");
  lapiz.setAttribute("aria-pressed", String(vista.editandoCats));
  lapiz.setAttribute("aria-label", t(vista.editandoCats ? "tienda.cat.listo" : "tienda.cat.editar"));
  lapiz.title = t(vista.editandoCats ? "tienda.cat.listo" : "tienda.cat.editar");
  lapiz.addEventListener("click", () => acciones.editarCats(!vista.editandoCats));
  const visibles = vista.categorias.filter((c) => (!vista.quitados || cuentaDe(c, true) > 0) || (vista.editandoCats && c.nueva));
  const total = vista.categorias.reduce((s, c) => s + cuentaDe(c, vista.quitados), 0);
  nav.append(botonCategoria(t("tienda.categorias.todas"), total, null, vista, acciones));
  const grupos = new Map();
  for (const c of visibles) { if (!grupos.has(c.categoria[0])) grupos.set(c.categoria[0], []); grupos.get(c.categoria[0]).push(c); }
  const vacia = (lista) => lista.every((c) => c.cuantos === 0 && (c.quitados ?? 0) === 0);
  for (const [tipo, hijas] of grupos) {
    const suma = hijas.reduce((s, c) => s + cuentaDe(c, vista.quitados), 0);
    const comun = { oculta: !vista.quitados && ocultaEnJuego(hijas), clave: String(tipo), nueva: hijas.every((c) => c.nueva), vacia: vacia(hijas) };
    const reales = hijas.filter((c) => !c.soloGrupo);
    if (reales.length === 1 && reales[0].categoria[1] < 0 && hijas.length === 1) {
      nav.append(botonCategoria(hijas[0].grupo, suma, hijas[0].categoria, vista, acciones, false, comun));
      continue;
    }
    nav.append(botonCategoria(hijas[0].grupo, suma, [tipo], vista, acciones, false, comun));
    // Las hijas se muestran solo si el grupo (o una de ellas) está elegido: la lista no se vuelve interminable.
    if (!(vista.categoria && vista.categoria[0] === tipo)) continue;
    for (const c of reales) {
      const clave = claveNombre(c.categoria);
      nav.append(botonCategoria(c.hoja ? `${c.sub} › ${c.hoja}` : c.sub ?? c.grupo, cuentaDe(c, vista.quitados), c.categoria, vista, acciones, true, {
        oculta: !vista.quitados && ocultaEnJuego([c]), clave, nueva: !!c.nueva, vacia: vacia([c]), destino: c.categoria[1] >= 1 ? c.categoria : null,
      }));
    }
    if (vista.editandoCats) nav.append(botonNueva(t("tienda.cat.nuevaSub"), String(tipo), vista, acciones, true));
  }
  if (vista.editandoCats) nav.append(botonNueva(t("tienda.cat.nuevoGrupo"), "", vista, acciones, false));
}

/** «+ Nueva categoría»: pide el nombre ahí mismo y la guarda con el siguiente número libre. */
function botonNueva(texto, padre, vista, acciones, hija) {
  const b = document.createElement("button");
  b.type = "button";
  b.className = "cat-boton nueva" + (hija ? " hija" : "");
  b.innerHTML = `${icono("plus", "chico")}<span class="nombre-cat"></span>`;
  b.querySelector("span").textContent = texto;
  b.addEventListener("click", () => {
    const n = siguienteLibre(vista.categorias, padre);
    if (n > 255) { aviso("peligro", t("tienda.err.destino")); return; }
    const clave = padre ? `${padre}.${n}` : String(n);
    const fila = document.createElement("div");
    b.replaceWith(fila);
    fila.append(b);
    campoNombre(fila, b, "", clave, acciones);
  });
  return b;
}

function pintarCentro(centro, vista, acciones) {
  centro.innerHTML = "";
  if (!vista.articulos.length) {
    centro.innerHTML = `<div class="vacio pila centro">${icono("building-store", "grande")}<h2></h2><p class="secundario"></p></div>`;
    centro.querySelector("h2").textContent = t("tienda.vacio");
    centro.querySelector("p").textContent = vista.texto ? t("tienda.vacio.busqueda") : vista.quitados ? t("tienda.vacio.quitados") : "";
    if (!vista.texto && !vista.quitados && !vista.categorias.some((c) => c.cuantos || c.quitados)) {
      centro.querySelector("p").textContent = t("tienda.llenar.explica");
      const b = document.createElement("button");
      b.className = "boton principal";
      b.textContent = t("tienda.llenar.boton");
      b.addEventListener("click", acciones.llenar);
      centro.firstElementChild.append(b);
    }
    return;
  }
  const ul = document.createElement("ul");
  ul.className = "tienda-cuadricula";
  ul.setAttribute("aria-label", t("tienda.cuadricula.aria"));
  const conArrastre = { ...acciones, arrastrable: !vista.quitados };
  for (const a of vista.articulos) ul.append(carta(a, a.guid === vista.seleccionado, conArrastre));
  centro.append(ul);
  if (vista.articulos.length < vista.total) {
    const mas = document.createElement("button");
    mas.className = "boton secundario";
    mas.textContent = t("tienda.masResultados");
    mas.addEventListener("click", acciones.masResultados);
    centro.append(mas);
  }
}

function carta(a, elegido, acciones) {
  const li = document.createElement("li");
  const b = document.createElement("button");
  b.type = "button";
  b.className = "carta-articulo";
  b.setAttribute("aria-pressed", String(elegido));
  // El icono general se cambia por la imagen del objeto en cuanto llega (ver ponerIconos).
  b.innerHTML = `<span class="marco-icono" data-obj="${a.objeto}">${icono("building-store")}</span><span class="nombre" data-n></span><span class="precio" data-p></span>`;
  b.querySelector("[data-n]").textContent = a.nombre;
  b.querySelector("[data-p]").textContent = precios(a).join(" · ") || t("tienda.sinPrecio");
  if (a.oculto > 0) {
    b.classList.add("oculta-juego");
    b.insertAdjacentHTML("beforeend", `<span class="marca-oculta">${icono("eye-off", "chico")}</span>`);
    b.title = t(`tienda.juego.razon${a.oculto}`);
  }
  b.addEventListener("click", () => acciones.elegir(a));
  // Se arrastra a una categoría de la izquierda para cambiarla de lugar (solo los vigentes).
  if (acciones.arrastrable) {
    b.draggable = true;
    b.addEventListener("dragstart", (e) => { e.dataTransfer.setData("text/rom-guid", String(a.guid)); e.dataTransfer.effectAllowed = "move"; b.classList.add("arrastrando"); });
    b.addEventListener("dragend", () => b.classList.remove("arrastrando"));
  }
  li.append(b);
  return li;
}

function pintarDetalle(panel, vista, acciones) {
  const a = vista.articulos.find((x) => x.guid === vista.seleccionado);
  panel.innerHTML = "";
  if (!a) {
    panel.innerHTML = `<h3></h3><p class="secundario"></p>`;
    panel.querySelector("h3").textContent = t("tienda.detalle.titulo");
    panel.querySelector("p").textContent = t("tienda.detalle.vacio");
    return;
  }
  panel.innerHTML = `
    <span class="marco-icono" data-obj="${a.objeto}">${icono("building-store")}</span>
    <h2 data-n></h2>
    <span class="secundario" data-sub></span>
    <div data-estado></div>
    <h3 data-ptitulo></h3>
    <div class="fila precios" data-precios></div>
    <div data-form hidden></div>
    <div class="acciones-detalle" data-acciones></div>`;
  panel.querySelector("[data-n]").textContent = a.nombre;
  panel.querySelector("[data-sub]").textContent = `${t("tienda.objeto", { id: a.objeto })} · ${a.ruta ?? textoCategoria(a.categoria)}`;
  panel.querySelector("[data-estado]").innerHTML = estado(vista.quitados ? "aviso" : "exito", t(vista.quitados ? "tienda.estado.quitado" : "tienda.estado.vigente"))
    + (!vista.quitados && a.oculto > 0 ? ` ${estado("peligro", t("tienda.juego.noSale"))}<p class="secundario">${t(`tienda.juego.razon${a.oculto}`)}</p>` : "");
  panel.querySelector("[data-ptitulo]").textContent = t("tienda.detalle.precios");
  const lugar = panel.querySelector("[data-precios]");
  const lista = precios(a);
  for (const p of lista.length ? lista : [t("tienda.sinPrecio")]) {
    const chip = document.createElement("span");
    chip.className = "chip-precio";
    chip.textContent = p;
    lugar.append(chip);
  }
  const acc = panel.querySelector("[data-acciones]");
  const boton = (clase, nombreIcono, texto, alClic) => {
    const b = document.createElement("button");
    b.type = "button";
    b.className = `boton ${clase}`;
    b.innerHTML = `${icono(nombreIcono, "chico")}<span></span>`;
    b.querySelector("span").textContent = texto;
    b.setAttribute("aria-label", `${texto} — ${a.nombre}`);
    b.addEventListener("click", alClic);
    acc.append(b);
  };
  if (vista.editando && !vista.quitados) { formularioPrecio(panel.querySelector("[data-form]"), a, acciones); acc.hidden = true; return; }
  if (!vista.quitados) boton("secundario", "adjustments-horizontal", t("tienda.cambiarPrecio"), () => acciones.editar(true));
  boton(vista.quitados ? "principal" : "secundario", vista.quitados ? "arrow-back-up" : "minus", t(vista.quitados ? "tienda.volver" : "tienda.quitar"), () => acciones.accionar(a));
}

function formularioPrecio(form, a, acciones) {
  form.hidden = false;
  form.className = "pila";
  form.innerHTML = `
    <div class="campo"><label for="p-dia"></label><input id="p-dia" inputmode="numeric" autocomplete="off"></div>
    <div class="campo"><label for="p-bon"></label><input id="p-bon" inputmode="numeric" autocomplete="off"></div>
    <div class="campo"><label for="p-gra"></label><input id="p-gra" inputmode="numeric" autocomplete="off"></div>
    <p class="secundario" data-ayuda></p>
    <div class="fila nota" data-error hidden>${estado("peligro", t("bitacora.error"))}<span class="frase"></span></div>
    <p class="secundario" data-respaldo></p>
    <div class="acciones-detalle">
      <button type="button" class="boton principal" data-guardar></button>
      <button type="button" class="boton secundario" data-cancelar></button>
    </div>`;
  const $ = (s) => form.querySelector(s);
  $('label[for="p-dia"]').textContent = t("tienda.precio.diamantes");
  $('label[for="p-bon"]').textContent = t("tienda.precio.bonificacion");
  $('label[for="p-gra"]').textContent = t("tienda.precio.gratis");
  $("[data-ayuda]").textContent = t("tienda.precio.ayuda", { max: numero(PRECIO_MAXIMO) });
  $("[data-respaldo]").textContent = t("tienda.respaldoNota");
  $("[data-guardar]").textContent = t("tienda.cambiarPrecio.guardar");
  $("[data-cancelar]").textContent = t("comun.cancelar");
  $("#p-dia").value = String(a.diamantes || "");
  $("#p-bon").value = String(a.bonificacion || "");
  $("#p-gra").value = String(a.gratis || "");
  const leer = () => ({ diamantes: num($("#p-dia").value), bonificacion: num($("#p-bon").value), gratis: num($("#p-gra").value) });
  const revisar = () => {
    const p = leer();
    const v = Object.values(p);
    const mal = v.some((x) => Number.isNaN(x) || x > PRECIO_MAXIMO);
    const sinPrecio = v.every((x) => x === 0);
    const err = $("[data-error]");
    err.hidden = !(mal || sinPrecio);
    $("[data-error] .frase").textContent = t(mal ? "tienda.err.precioFuera" : "tienda.err.sinPrecio");
    $("[data-guardar]").disabled = mal || sinPrecio;
  };
  form.addEventListener("input", revisar);
  revisar();
  $("[data-cancelar]").addEventListener("click", () => acciones.editar(false));
  $("[data-guardar]").addEventListener("click", async () => {
    $("[data-guardar]").disabled = true;
    if (!(await acciones.guardarPrecio(a, leer()))) $("[data-guardar]").disabled = false;
  });
  form.addEventListener("keydown", (e) => {
    if (e.key === "Escape") { e.stopPropagation(); acciones.editar(false); }
    else if (e.key === "Enter" && !$("[data-guardar]").disabled) $("[data-guardar]").click();
  });
}

// ───────────── Agregar: tres pasos en una hoja ─────────────

/** Devuelve true si se agregó un artículo. */
function dialogoAgregar(categorias, inicial = null) {
  return new Promise((resolver) => {
    const velo = document.createElement("div");
    velo.className = "velo";
    velo.setAttribute("role", "dialog");
    velo.setAttribute("aria-modal", "true");
    velo.innerHTML = `
      <div class="hoja ancha agregar-articulo">
        <h3></h3>
        <div class="pila" data-paso></div>
        <div class="acciones">
          <button class="boton secundario" data-cancelar></button>
          <button class="boton secundario" data-atras></button>
          <button class="boton principal" data-siguiente></button>
        </div>
      </div>`;
    const $ = (s) => velo.querySelector(s);
    $("h3").textContent = t("tienda.agregar.titulo");
    $("[data-cancelar]").textContent = t("comun.cancelar");
    $("[data-atras]").textContent = t("tienda.atras");

    const estadoD = { paso: 1, objeto: null, categoria: inicial, selCat: null, precios: { dia: "", bon: "", gra: "" }, hecho: false };
    let busca = null;

    const cerrar = (r) => {
      document.removeEventListener("keydown", tecla);
      velo.classList.remove("visible");
      setTimeout(() => { velo.remove(); resolver(r); }, 200);
    };
    const tecla = (e) => { if (e.key === "Escape") cerrar(false); };
    document.addEventListener("keydown", tecla);

    function pasar(paso) {
      estadoD.paso = paso;
      const cont = $("[data-paso]");
      $("[data-atras]").hidden = paso === 1;
      const sig = $("[data-siguiente]");
      sig.disabled = false;
      sig.onclick = null;
      sig.textContent = t(paso === 3 ? "tienda.confirmar.agregar" : "tienda.siguiente");
      if (paso === 1) paso1(cont, sig);
      else if (paso === 2) paso2(cont, sig);
      else paso3(cont, sig);
    }

    function paso1(cont, sig) {
      cont.innerHTML = `
        <h4></h4><p class="secundario"></p>
        <div class="campo buscador">
          <label for="buscar-objeto" class="oculto"></label>
          <div class="con-icono">${icono("search")}<input id="buscar-objeto" type="text" autocomplete="off"></div>
        </div>
        <ul class="resultados objetos" data-objetos aria-live="polite"></ul>`;
      cont.querySelector("h4").textContent = t("tienda.paso1");
      cont.querySelector("p").textContent = t("tienda.paso1.explica");
      cont.querySelector("label").textContent = t("tienda.paso1");
      const entrada = cont.querySelector("input");
      const ul = cont.querySelector("[data-objetos]");
      sig.disabled = !estadoD.objeto;
      const pintarLista = (objetos, mensaje) => {
        ul.innerHTML = "";
        if (mensaje) { const li = document.createElement("li"); li.className = "secundario"; li.textContent = mensaje; ul.append(li); return; }
        for (const o of objetos) {
          const li = document.createElement("li");
          const b = document.createElement("button");
          b.type = "button";
          b.className = "resultado-objeto" + (estadoD.objeto?.id === o.id ? " elegido" : "");
          b.setAttribute("aria-pressed", String(estadoD.objeto?.id === o.id));
          b.innerHTML = `<span class="fila entre"><strong data-n></strong><span data-m></span></span><span class="secundario" data-i></span>`;
          b.querySelector("[data-n]").textContent = o.nombre;
          b.querySelector("[data-i]").textContent = t("tienda.objeto", { id: o.id });
          b.querySelector("[data-m]").innerHTML = estado(o.yaSeVende ? "exito" : "aviso", t(o.yaSeVende ? "tienda.yaSeVende" : "tienda.nuncaEstuvo"));
          b.addEventListener("click", () => {
            estadoD.objeto = o;
            estadoD.categoria = inicial;
            if (o.sugerido) {
              estadoD.categoria = o.sugerido.categoria.join("|");
              estadoD.precios = { dia: String(o.sugerido.diamantes || ""), bon: String(o.sugerido.bonificacion || ""), gra: String(o.sugerido.gratis || "") };
            } else estadoD.precios = { dia: "", bon: "", gra: "" };
            pintarLista(objetos);
            sig.disabled = false;
          });
          li.append(b);
          ul.append(li);
        }
      };
      pintarLista([], t("tienda.busca.minimo"));
      entrada.addEventListener("input", () => {
        clearTimeout(busca);
        const texto = entrada.value.trim();
        if (texto.length < 2 && !/^\d+$/.test(texto)) return pintarLista([], t("tienda.busca.minimo"));
        busca = setTimeout(async () => {
          const r = await pedir("tienda.buscarObjeto", { texto });
          if (!velo.isConnected) return;
          if (!r.ok) return pintarLista([], r.frase);
          pintarLista(r.objetos, r.objetos.length ? null : t("tienda.busca.nada"));
        }, 300);
      });
      entrada.focus();
    }

    function paso2(cont, sig) {
      cont.innerHTML = `
        <h4></h4>
        <p class="secundario" data-objeto></p>
        <div data-cat></div>
        <div class="fila precios-campos">
          <div class="campo"><label for="p-dia"></label><input id="p-dia" inputmode="numeric" autocomplete="off"></div>
          <div class="campo"><label for="p-bon"></label><input id="p-bon" inputmode="numeric" autocomplete="off"></div>
          <div class="campo"><label for="p-gra"></label><input id="p-gra" inputmode="numeric" autocomplete="off"></div>
        </div>
        <p class="secundario" data-ayuda></p>
        <div class="fila nota" data-error hidden>${estado("peligro", t("bitacora.error"))}<span class="frase"></span></div>`;
      cont.querySelector("h4").textContent = t("tienda.paso2");
      cont.querySelector("[data-objeto]").textContent = t("tienda.resumen.objeto", { nombre: estadoD.objeto.nombre, id: estadoD.objeto.id });
      cont.querySelector('label[for="p-dia"]').textContent = t("tienda.precio.diamantes");
      cont.querySelector('label[for="p-bon"]').textContent = t("tienda.precio.bonificacion");
      cont.querySelector('label[for="p-gra"]').textContent = t("tienda.precio.gratis");
      cont.querySelector("[data-ayuda]").textContent = t("tienda.precio.ayuda", { max: numero(PRECIO_MAXIMO) });
      cont.querySelector("#p-dia").value = estadoD.precios.dia;
      cont.querySelector("#p-bon").value = estadoD.precios.bon;
      cont.querySelector("#p-gra").value = estadoD.precios.gra;
      const opciones = categorias.map((c) => ({ valor: c.categoria.join("|"), texto: t("tienda.categoria.opcion", { texto: c.ruta ?? textoCategoria(c.categoria), n: numero(c.cuantos) }) }));
      const valor = opciones.some((o) => o.valor === estadoD.categoria) ? estadoD.categoria : opciones[0]?.valor;
      estadoD.categoria = valor;
      estadoD.selCat = selector(cont.querySelector("[data-cat]"), { etiqueta: t("tienda.categoria.label"), opciones, valor, alCambiar: (v) => { estadoD.categoria = v; } });
      const revisar = () => {
        const d = num(cont.querySelector("#p-dia").value), b = num(cont.querySelector("#p-bon").value), g = num(cont.querySelector("#p-gra").value);
        const cualquiera = [d, b, g];
        const mal = cualquiera.some((x) => Number.isNaN(x) || x > PRECIO_MAXIMO);
        const sinPrecio = cualquiera.every((x) => x === 0);
        const err = cont.querySelector("[data-error]");
        const vacios = cont.querySelector("#p-dia").value + cont.querySelector("#p-bon").value + cont.querySelector("#p-gra").value === "";
        err.hidden = vacios || !(mal || sinPrecio);
        err.querySelector(".frase").textContent = t(mal ? "tienda.err.precioFuera" : "tienda.err.sinPrecio");
        sig.disabled = mal || sinPrecio;
        if (!mal && !sinPrecio) estadoD.precios = { dia: cont.querySelector("#p-dia").value, bon: cont.querySelector("#p-bon").value, gra: cont.querySelector("#p-gra").value };
      };
      cont.addEventListener("input", revisar);
      revisar();
    }

    function paso3(cont, sig) {
      const cat = estadoD.categoria.split("|").map(Number);
      const p = { diamantes: num(estadoD.precios.dia), bonificacion: num(estadoD.precios.bon), gratis: num(estadoD.precios.gra) };
      cont.innerHTML = `
        <h4></h4>
        <ul class="lista-llana">
          <li>${icono("building-store", "chico")}<span data-objeto></span></li>
          <li>${icono("list-details", "chico")}<span data-cat></span></li>
          <li>${icono("database", "chico")}<span data-precio></span></li>
        </ul>
        <div class="fila nota" data-nuevo hidden>${estado("aviso", t("aviso.aviso"))}<span class="frase"></span></div>
        <p class="secundario" data-respaldo></p>
        <div class="fila nota" data-error hidden>${estado("peligro", t("bitacora.error"))}<span class="frase"></span></div>`;
      cont.querySelector("h4").textContent = t("tienda.paso3");
      cont.querySelector("[data-objeto]").textContent = t("tienda.resumen.objeto", { nombre: estadoD.objeto.nombre, id: estadoD.objeto.id });
      cont.querySelector("[data-cat]").textContent = t("tienda.resumen.categoria", { texto: textoCategoria(cat) });
      cont.querySelector("[data-precio]").textContent = t("tienda.resumen.precios", { texto: precios(p).join(" · ") });
      cont.querySelector("[data-respaldo]").textContent = t("tienda.respaldoNota");
      if (!estadoD.objeto.yaSeVende) {
        const n = cont.querySelector("[data-nuevo]");
        n.hidden = false;
        n.querySelector(".frase").textContent = t("tienda.aviso.nuncaEstuvo");
      }
      sig.onclick = async () => {
        sig.disabled = true;
        const r = await pedir("tienda.agregar", { objeto: estadoD.objeto.id, categoria: cat, ...p });
        if (r.ok) { aviso("exito", r.frase); estadoD.hecho = true; return cerrar(true); }
        const err = cont.querySelector("[data-error]");
        err.hidden = false;
        err.querySelector(".frase").textContent = r.frase ?? "";
        sig.disabled = false;
      };
    }

    $("[data-cancelar]").addEventListener("click", () => cerrar(false));
    $("[data-atras]").addEventListener("click", () => pasar(estadoD.paso - 1));
    $("[data-siguiente]").addEventListener("click", () => { if (estadoD.paso < 3) pasar(estadoD.paso + 1); });
    velo.addEventListener("click", (e) => { if (e.target === velo) cerrar(false); });
    document.body.append(velo);
    requestAnimationFrame(() => velo.classList.add("visible"));
    pasar(1);
  });
}
