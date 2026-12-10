import { icono, estado, aviso } from "../piezas.js";
import { pedir } from "../puente.js";
import { t, fecha, hora, idioma } from "../idioma.js";

// Bitácora (flujo, paso 9): lista por día, lo más reciente arriba. Cada renglón: hora, estado con icono y
// palabra, y la frase. Los que traen detalle se despliegan; «Copiar detalle» lo deja listo para pegarlo
// en un chat con Claude. «Errores y avisos» deja solo lo que pide atención.
// opciones.enError: abrir filtrado y con el último error desplegado (botón «Ver qué pasó» de Inicio).

const TIPO = { info: "exito", aviso: "aviso", error: "peligro" };
const MAXIMO = 500;

export async function mostrar(el, seccion, opciones = {}) {
  el.innerHTML = `
    <div class="pila bitacora">
      <div class="fila">${icono("list-details")}<h1></h1></div>
      <p class="secundario" data-explica></p>
      <div class="segmentos" role="group" data-filtro>
        <button class="segmento" data-f="todo"></button>
        <button class="segmento" data-f="errores"></button>
      </div>
      <div data-lista><div class="fila">${icono("loader-2", "gira")}<span class="secundario"></span></div></div>
      <p class="pista" data-pie></p>
    </div>`;
  el.querySelector("h1").textContent = t("bitacora.titulo");
  el.querySelector("[data-explica]").textContent = t("bitacora.explica");
  el.querySelector('[data-f="todo"]').textContent = t("bitacora.todo");
  el.querySelector('[data-f="errores"]').textContent = t("bitacora.errores");
  el.querySelector("[data-lista] .secundario").textContent = t("comun.revisando");

  const r = await pedir("bitacora.leer");
  const eventos = (r.eventos ?? []).map((e, i) => ({ ...e, id: i, cuando: new Date(e.hora) }));
  let filtro = opciones.enError ? "errores" : "todo";
  const abiertos = new Set();
  if (opciones.enError) {
    const ultimo = eventos.find((e) => e.nivel !== "info");
    if (ultimo) abiertos.add(ultimo.id);
  }

  const pie = [];
  if (eventos.length >= MAXIMO) pie.push(t("bitacora.limite", { n: MAXIMO }));
  if (idioma() !== "es") pie.push(t("bitacora.textoOriginal"));
  el.querySelector("[data-pie]").textContent = pie.join(" ");

  const pintar = () => {
    el.querySelectorAll("[data-f]").forEach((b) => b.setAttribute("aria-pressed", String(b.dataset.f === filtro)));
    const lista = el.querySelector("[data-lista]");
    const visibles = filtro === "errores" ? eventos.filter((e) => e.nivel !== "info") : eventos;
    if (!visibles.length) {
      lista.innerHTML = `<p class="vacio"></p>`;
      lista.firstElementChild.textContent = t(filtro === "errores" && eventos.length ? "bitacora.sinErrores" : "bitacora.vacia");
      return;
    }
    lista.innerHTML = "";
    for (const [dia, delDia] of porDia(visibles)) {
      const grupo = document.createElement("section");
      grupo.className = "dia";
      grupo.innerHTML = `<h2></h2><ul class="renglones"></ul>`;
      grupo.querySelector("h2").textContent = dia;
      const ul = grupo.querySelector("ul");
      for (const e of delDia) ul.append(renglon(e, abiertos.has(e.id)));
      lista.append(grupo);
    }
  };

  const renglon = (e, abierto) => {
    const li = document.createElement("li");
    li.className = `renglon ${e.nivel}`;
    li.dataset.id = e.id;
    const conDetalle = Boolean(e.detalle);
    li.innerHTML = `
      <${conDetalle ? 'button type="button" aria-expanded="' + abierto + '"' : "div"} class="cabeza">
        <span class="hora"></span>
        ${estado(TIPO[e.nivel] ?? "apagado", t(`bitacora.${e.nivel}`))}
        <span class="frase"></span>
        ${e.zona != null ? `<span class="zona"></span>` : ""}
        ${conDetalle ? icono("chevron-down", "chico flecha") : ""}
      </${conDetalle ? "button" : "div"}>
      ${conDetalle ? `<div class="detalle" ${abierto ? "" : "hidden"}>
        <pre></pre>
        <button type="button" class="boton secundario" data-copiar>${icono("copy", "chico")}<span></span></button>
      </div>` : ""}`;
    li.querySelector(".hora").textContent = hora(e.cuando);
    li.querySelector(".frase").textContent = e.frase;
    if (e.zona != null) li.querySelector(".zona").textContent = t("bitacora.zona", { numero: e.zona });
    if (conDetalle) {
      li.querySelector("pre").textContent = e.detalle;
      li.querySelector("[data-copiar] span").textContent = t("bitacora.copiar");
      li.querySelector(".cabeza").title = t("bitacora.verDetalle");
    }
    return li;
  };

  el.querySelector("[data-filtro]").addEventListener("click", (ev) => {
    const b = ev.target.closest("[data-f]");
    if (!b || b.dataset.f === filtro) return;
    filtro = b.dataset.f;
    pintar();
  });

  el.querySelector("[data-lista]").addEventListener("click", async (ev) => {
    const li = ev.target.closest(".renglon");
    if (!li) return;
    const e = eventos[Number(li.dataset.id)];
    if (ev.target.closest("[data-copiar]")) {
      const ok = await copiar(textoParaCopiar(e));
      aviso(ok ? "exito" : "aviso", t(ok ? "bitacora.copiado" : "bitacora.noCopio"));
      return;
    }
    const cabeza = ev.target.closest("button.cabeza");
    if (!cabeza) return;
    const abrir = !abiertos.has(e.id);
    if (abrir) abiertos.add(e.id); else abiertos.delete(e.id);
    cabeza.setAttribute("aria-expanded", String(abrir));
    li.querySelector(".detalle").hidden = !abrir;
  });

  pintar();
  if (opciones.enError) el.querySelector('.renglon [aria-expanded="true"]')?.scrollIntoView({ block: "center" });
}

/** Agrupa por día con «Hoy», «Ayer» o la fecha. Los eventos ya llegan del más reciente al más viejo. */
function porDia(eventos) {
  const grupos = new Map();
  const hoy = new Date(); hoy.setHours(0, 0, 0, 0);
  const ayer = new Date(hoy); ayer.setDate(ayer.getDate() - 1);
  for (const e of eventos) {
    const d = new Date(e.cuando); d.setHours(0, 0, 0, 0);
    const nombre = d.getTime() === hoy.getTime() ? t("bitacora.hoy")
      : d.getTime() === ayer.getTime() ? t("bitacora.ayer")
      : primeraMayuscula(fecha(d, { weekday: "long", day: "numeric", month: "long" }));
    if (!grupos.has(nombre)) grupos.set(nombre, []);
    grupos.get(nombre).push(e);
  }
  return grupos;
}

const primeraMayuscula = (s) => s.charAt(0).toUpperCase() + s.slice(1);

/** Lo que se pega en el chat: cuándo, qué acción, la frase y el detalle completo. */
function textoParaCopiar(e) {
  return [`${e.hora} · ${e.nivel} · ${e.accion}${e.zona != null ? ` · zona ${e.zona}` : ""}`, e.frase, "", e.detalle].join("\n");
}

async function copiar(texto) {
  try {
    await navigator.clipboard.writeText(texto);
    return true;
  } catch {
    // WebView2 puede negar el portapapeles moderno: se usa el método viejo con un campo escondido.
    const campo = document.createElement("textarea");
    campo.value = texto;
    campo.setAttribute("readonly", "");
    campo.style.position = "fixed";
    campo.style.opacity = "0";
    document.body.append(campo);
    campo.select();
    let ok = false;
    try { ok = document.execCommand("copy"); } catch { ok = false; }
    campo.remove();
    return ok;
  }
}
