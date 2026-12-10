import { icono, estado, hoja, aviso } from "../piezas.js";
import { pedir, enviar, escuchar } from "../puente.js";
import { t } from "../idioma.js";
import { ir } from "../app.js";

// Addons del juego: cuáles hay, qué hace cada uno y prenderlos o apagarlos. Apagar es cambiarle el nombre al .toc del addon
// (no se borra nada); el juego los lee al abrirse, así que cada cambio avisa que se nota al abrir el juego de nuevo.
// Agrupados por lo que hacen; los que son librerías van al final y avisan que otros addons las usan.
const GRUPOS = ["mando", "mio", "gm", "mapa", "interfaz", "lib", "otros"];
const FILTROS = ["todos", "encendido", "apagado"];

export async function mostrar(el, seccion) {
  el.innerHTML = `
    <div class="pila addons">
      <div class="fila entre">
        <div class="fila">${icono(seccion.icono)}<h1></h1></div>
        <div class="fila">
          <span class="secundario" data-cuantos></span>
          <button type="button" class="boton secundario" data-releer>${icono("refresh", "chico")}<span></span></button>
          <button type="button" class="boton principal" data-agregar>${icono("plus", "chico")}<span></span></button>
        </div>
      </div>
      <p class="secundario" data-explica></p>
      <div data-aviso></div>
      <div class="fila herramientas" data-herramientas>
        <div class="campo buscador">
          <label for="buscar-addon" class="oculto" data-etiqueta></label>
          <div class="con-icono">${icono("search")}<input id="buscar-addon" type="text" autocomplete="off"></div>
        </div>
        <div class="segmentos" role="group" data-segmentos></div>
      </div>
      <div data-lista><div class="fila">${icono("loader-2", "gira")}<span class="secundario"></span></div></div>
    </div>`;
  const $ = (s) => el.querySelector(s);
  $("h1").textContent = t("addons.titulo");
  $("[data-explica]").textContent = t("addons.explica");
  $("[data-etiqueta]").textContent = t("addons.buscar.label");
  $("[data-releer] span").textContent = t("addons.releer");
  $("[data-agregar] span").textContent = t("addons.agregar");
  $("#buscar-addon").placeholder = t("addons.buscar.placeholder");
  $("[data-lista] .secundario").textContent = t("comun.revisando");
  $("[data-segmentos]").innerHTML = FILTROS.map((f) => `<button class="segmento" data-filtro="${f}" aria-pressed="${f === "todos"}"></button>`).join("");
  const textoFiltro = { todos: t("addons.filtro.todos"), encendido: t("addons.estado.encendido"), apagado: t("addons.estado.apagado") };
  for (const b of el.querySelectorAll("[data-filtro]")) b.textContent = textoFiltro[b.dataset.filtro];

  const vista = { todos: [], texto: "", filtro: "todos", cambiado: false, juegoAbierto: false };

  async function cargar() {
    const r = await pedir("addons.leer");
    if (!el.isConnected) return;
    if (!r.ok) return pintarError(el, r);
    vista.todos = r.addons;
    vista.juegoAbierto = !!r.juegoAbierto;
    pintar();
  }

  function visibles() {
    const q = vista.texto.toLowerCase();
    return vista.todos.filter((a) => {
      if (vista.filtro === "encendido" && a.estado !== "encendido") return false;
      if (vista.filtro === "apagado" && a.estado === "encendido") return false;
      return !q || `${a.titulo} ${a.carpeta} ${a.que ?? ""}`.toLowerCase().includes(q);
    });
  }

  function pintar() {
    const encendidos = vista.todos.filter((a) => a.estado === "encendido").length;
    $("[data-cuantos]").textContent = t("addons.cuantos", { n: vista.todos.length, m: encendidos });
    $("[data-herramientas]").hidden = false;
    const avisoEl = $("[data-aviso]");
    avisoEl.innerHTML = "";
    if (vista.cambiado || vista.juegoAbierto) {
      avisoEl.innerHTML = `<div class="fila nota">${estado("aviso", t("aviso.aviso"))}<span class="frase"></span></div>`;
      avisoEl.querySelector(".frase").textContent = t(vista.juegoAbierto ? "addons.juegoAbierto" : "addons.reinicio");
    }
    const lista = $("[data-lista]");
    const mostrar = visibles();
    if (!mostrar.length) {
      lista.innerHTML = `<div class="vacio pila centro">${icono("search", "grande")}<h2></h2></div>`;
      lista.querySelector("h2").textContent = t("addons.vacio");
      return;
    }
    lista.innerHTML = "";
    for (const g of GRUPOS) {
      const delGrupo = mostrar.filter((a) => (GRUPOS.includes(a.grupo) ? a.grupo : "otros") === g);
      if (!delGrupo.length) continue;
      const sec = document.createElement("section");
      sec.className = "seccion-addons";
      sec.innerHTML = `<h2></h2><div class="rejilla"></div>`;
      sec.querySelector("h2").textContent = t(`addons.grupo.${g}`);
      const nombres = new Set(vista.todos.map((x) => x.carpeta));
      const hijosDe = (c) => delGrupo.filter((x) => x.padre === c);
      const raices = delGrupo.filter((x) => !x.padre || !nombres.has(x.padre) || !delGrupo.some((y) => y.carpeta === x.padre));
      for (const a of raices) {
        sec.querySelector(".rejilla").append(tarjeta(a));
        for (const h of hijosDe(a.carpeta)) sec.querySelector(".rejilla").append(tarjeta(h, true));
      }
      lista.append(sec);
    }
  }

  function tarjeta(a, hijo = false) {
    const prendido = a.estado === "encendido";
    const div = document.createElement("div");
    div.className = hijo ? "tarjeta addon hijo" : "tarjeta addon";
    div.innerHTML = `
      <div class="fila entre">
        <div class="fila">${icono("puzzle")}<strong data-nombre></strong></div>
        <span data-estado></span>
      </div>
      <p class="que" data-que></p>
      <div class="fila nota" data-nota hidden>${estado("aviso", t("aviso.aviso"))}<span class="frase"></span></div>
      <p class="secundario" data-uso hidden></p>
      <div class="acciones-detalle"><button type="button" class="boton" data-cambiar></button><button type="button" class="boton secundario" data-quitar></button></div>`;
    const $c = (s) => div.querySelector(s);
    $c("[data-nombre]").textContent = a.titulo;
    $c("[data-estado]").innerHTML = prendido ? estado("exito", t("addons.estado.encendido"))
      : estado("apagado", t(a.estado === "apagadoAMano" ? "addons.estado.apagadoAMano" : "addons.estado.apagado"));
    $c("[data-que]").textContent = a.que ?? "";
    if (a.aviso) { $c("[data-nota]").hidden = false; $c("[data-nota] .frase").textContent = a.aviso; }
    if (a.usadoPor) { $c("[data-uso]").hidden = false; $c("[data-uso]").textContent = t("addons.usadoPor", { lista: a.usadoPor }); }
    if (a.padre) { const p = document.createElement("p"); p.className = "secundario"; p.textContent = t("addons.parteDe", { padre: a.padre }); div.insertBefore(p, $c("[data-que]")); }
    const quitar = $c("[data-quitar]");
    quitar.textContent = t("addons.quitar");
    quitar.setAttribute("aria-label", `${t("addons.quitar")} — ${a.titulo}`);
    quitar.addEventListener("click", () => quitarAddon(a, quitar));
    const boton = $c("[data-cambiar]");
    boton.className = `boton ${prendido ? "secundario" : "principal"}`;
    boton.textContent = t(prendido ? "addons.apagar" : "addons.encender");
    boton.setAttribute("aria-label", `${boton.textContent} — ${a.titulo}`);
    boton.addEventListener("click", () => cambiar(a, !prendido, boton));
    return div;
  }

  async function cambiar(a, encender, boton) {
    if (!encender) {
      const aviso2 = a.grupo === "lib" && a.usadoPor ? " " + t("addons.apagar.biblioteca", { lista: a.usadoPor }) : "";
      const si = await hoja({
        titulo: t("addons.apagar.titulo", { nombre: a.titulo }),
        frase: t("addons.apagar.frase") + aviso2,
        confirmar: t("addons.apagar"),
        tipo: "peligroso",
      });
      if (!si) return;
    }
    boton.disabled = true;
    const r = await pedir("addons.cambiar", { carpeta: a.carpeta, encendido: encender });
    boton.disabled = false;
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) { vista.cambiado = true; cargar(); }
  }

  async function quitarAddon(a, boton) {
    const si = await hoja({ titulo: t("addons.quitar.titulo", { nombre: a.titulo }), frase: t("addons.quitar.frase") + (a.usadoPor || a.grupo === "lib" ? " " + t("addons.apagar.biblioteca", { lista: a.usadoPor ?? "" }) : ""), confirmar: t("addons.quitar"), tipo: "peligroso" });
    if (!si) return;
    boton.disabled = true;
    const r = await pedir("addons.quitar", { carpeta: a.carpeta });
    boton.disabled = false;
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) { vista.cambiado = true; cargar(); }
  }

  // Agregar: Windows abre el selector de carpeta y contesta con la ruta; el núcleo copia la carpeta a los addons del juego.
  const quitarOyente = escuchar("addons.origenElegido", async (m) => {
    if (!el.isConnected) return quitarOyente();
    const r = await pedir("addons.agregar", { origen: m.ruta });
    aviso(r.ok ? "exito" : "peligro", r.frase);
    if (r.ok) { vista.cambiado = true; cargar(); }
  });
  $("[data-agregar]").addEventListener("click", () => enviar("addons.elegirOrigen"));
  $("[data-releer]").addEventListener("click", cargar);

  $("#buscar-addon").addEventListener("input", (e) => { vista.texto = e.target.value.trim(); pintar(); });
  $("[data-segmentos]").addEventListener("click", (e) => {
    const b = e.target.closest("[data-filtro]");
    if (!b) return;
    vista.filtro = b.dataset.filtro;
    for (const s of el.querySelectorAll("[data-filtro]")) s.setAttribute("aria-pressed", String(s === b));
    pintar();
  });
  cargar();
}

function pintarError(el, r) {
  el.querySelector("[data-cuantos]").textContent = "";
  el.querySelector("[data-herramientas]").hidden = true;
  const lista = el.querySelector("[data-lista]");
  lista.innerHTML = `
    <div class="vacio pila centro">
      ${icono("alert-triangle", "grande")}
      <h2></h2>
      <p class="secundario"></p>
      <div class="fila centro"></div>
    </div>`;
  lista.querySelector("h2").textContent = t("bitacora.error");
  lista.querySelector("p").textContent = r.frase ?? "";
  const b = document.createElement("button");
  b.className = "boton secundario";
  b.textContent = t("inicio.verQuePaso");
  b.addEventListener("click", () => ir("bitacora", { enError: true }));
  lista.querySelector(".fila").append(b);
}
