// Piezas de la guía hechas una sola vez (§4 y §5). Las pantallas las usan, no las copian.
import { t } from "./idioma.js";

export function icono(nombre, clase = "") {
  return `<svg class="icono ${clase}" aria-hidden="true"><use href="iconos/iconos.svg#${nombre}"></use></svg>`;
}

const ESTADOS = {
  exito:   { icono: "circle-check" },
  aviso:   { icono: "alert-triangle" },
  peligro: { icono: "circle-x" },
  apagado: { icono: "power" },
};

/** Estado con icono y palabra, nunca solo color (§2.1). */
export function estado(tipo, palabra) {
  return `<span class="estado ${tipo}">${icono(ESTADOS[tipo].icono)}${palabra}</span>`;
}

function crear(html) {
  const t = document.createElement("template");
  t.innerHTML = html.trim();
  return t.content.firstElementChild;
}

const esperar = (ms) => new Promise((r) => setTimeout(r, ms));
const duracion = () => parseFloat(getComputedStyle(document.documentElement).getPropertyValue("--mov")) || 300;

/**
 * Hoja de confirmación (§4.2). Devuelve una promesa con true si se confirma.
 * opciones: { titulo, frase, confirmar, tipo: "peligroso" | "principal", cancelar, contenido (elemento opcional), ancha,
 *   soloConfirmar (sin botón de cancelar: hojas que solo informan, como Novedades) }
 */
// «otro»: tercer botón (secundario) entre Cancelar y el principal; si se pulsa, la hoja contesta "otro" en vez de true o false.
export function hoja({ titulo, frase, confirmar, tipo = "peligroso", cancelar = t("comun.cancelar"), contenido = null, ancha = false, soloConfirmar = false, otro = null }) {
  return new Promise((resolver) => {
    const velo = crear(`
      <div class="velo" role="dialog" aria-modal="true">
        <div class="hoja">
          <h3></h3>
          <p class="secundario"></p>
          <div class="acciones">
            <button class="boton secundario" data-r="no"></button>
            <button class="boton ${tipo}" data-r="si"></button>
          </div>
        </div>
      </div>`);
    velo.querySelector("h3").textContent = titulo;
    velo.querySelector("p").textContent = frase;
    if (contenido) velo.querySelector("p").after(contenido);
    if (ancha) velo.querySelector(".hoja").classList.add("ancha");
    velo.querySelector('[data-r="no"]').textContent = cancelar;
    if (soloConfirmar) velo.querySelector('[data-r="no"]').remove();
    if (otro) {
      const b = document.createElement("button");
      b.className = "boton secundario";
      b.dataset.r = "otro";
      b.textContent = otro;
      velo.querySelector('[data-r="si"]').before(b);
    }
    velo.querySelector('[data-r="si"]').innerHTML =
      (tipo === "peligroso" ? icono("alert-triangle", "chico") : "") + `<span></span>`;
    velo.querySelector('[data-r="si"] span').textContent = confirmar;

    const cerrar = async (r) => {
      document.removeEventListener("keydown", tecla);
      velo.classList.remove("visible");
      await esperar(duracion());
      velo.remove();
      resolver(r);
    };
    const tecla = (e) => { if (e.key === "Escape") cerrar(false); };
    velo.addEventListener("click", (e) => {
      if (e.target === velo) cerrar(false);
      const b = e.target.closest("[data-r]");
      if (b) cerrar(b.dataset.r === "otro" ? "otro" : b.dataset.r === "si");
    });
    document.addEventListener("keydown", tecla);
    document.body.append(velo);
    requestAnimationFrame(() => {
      velo.classList.add("visible");
      (velo.querySelector('[data-r="no"]') ?? velo.querySelector('[data-r="si"]')).focus();   // lo seguro primero
    });
  });
}

/** Aviso que aparece y se va (§5.5). Éxito e información se van a los 5 s; error y aviso se quedan. */
export function aviso(tipo, frase) {
  let pila = document.querySelector(".notificaciones");
  if (!pila) { pila = crear(`<div class="notificaciones" aria-live="polite"></div>`); document.body.append(pila); }
  const mapa = { exito: t("aviso.exito"), info: t("aviso.info"), aviso: t("aviso.aviso"), peligro: t("aviso.peligro") };
  const tipoEstado = tipo === "info" ? "apagado" : tipo;
  const iconoInfo = tipo === "info" ? icono("info-circle") : "";
  const el = crear(`
    <div class="notificacion" role="status">
      ${iconoInfo ? `<span class="estado apagado">${iconoInfo}${mapa.info}</span>` : estado(tipoEstado, mapa[tipo])}
      <span class="texto"></span>
      <button aria-label="${t("comun.cerrar")}">${icono("x", "chico")}</button>
    </div>`);
  el.querySelector(".texto").textContent = frase;
  const quitar = async () => { el.classList.remove("visible"); await esperar(duracion()); el.remove(); };
  el.querySelector("button").addEventListener("click", quitar);
  pila.append(el);
  requestAnimationFrame(() => el.classList.add("visible"));
  if (tipo === "exito" || tipo === "info") setTimeout(quitar, 5000);
}

/**
 * Selector (§4.3): se ve como campo, lista en superficie alta, opciones de 40 px.
 * Se maneja con ratón y teclado (flechas, Enter, Escape).
 */
export function selector(contenedor, { etiqueta, opciones, valor, alCambiar }) {
  const id = `sel-${Math.random().toString(36).slice(2, 8)}`;
  contenedor.innerHTML = `
    <div class="campo">
      <label id="${id}-l">${etiqueta}</label>
      <div class="selector">
        <button type="button" aria-haspopup="listbox" aria-labelledby="${id}-l">
          <span class="valor"></span>${icono("chevron-down", "chico")}
        </button>
        <ul role="listbox" aria-labelledby="${id}-l"></ul>
      </div>
    </div>`;
  const caja = contenedor.querySelector(".selector");
  const boton = caja.querySelector("button");
  const lista = caja.querySelector("ul");
  let actual = valor ?? opciones[0].valor;
  let activo = 0;

  const pintar = () => {
    lista.innerHTML = "";
    opciones.forEach((o, i) => {
      const li = document.createElement("li");
      li.role = "option";
      li.textContent = o.texto;
      li.setAttribute("aria-selected", String(o.valor === actual));
      li.classList.toggle("activo", i === activo);
      li.addEventListener("click", () => elegir(o.valor));
      lista.append(li);
    });
    boton.querySelector(".valor").textContent = opciones.find((o) => o.valor === actual)?.texto ?? "";
  };
  const abrir = (si) => {
    caja.classList.toggle("abierto", si);
    if (si) { activo = Math.max(0, opciones.findIndex((o) => o.valor === actual)); pintar(); }
  };
  const elegir = (v) => {
    abrir(false);
    if (v !== actual) { actual = v; pintar(); alCambiar?.(v); }
    boton.focus();
  };

  boton.addEventListener("click", () => abrir(!caja.classList.contains("abierto")));
  boton.addEventListener("keydown", (e) => {
    const abierto = caja.classList.contains("abierto");
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      if (!abierto) return abrir(true);
      activo = (activo + (e.key === "ArrowDown" ? 1 : -1) + opciones.length) % opciones.length;
      pintar();
    } else if (e.key === "Enter" && abierto) { e.preventDefault(); elegir(opciones[activo].valor); }
    else if (e.key === "Escape") abrir(false);
  });
  document.addEventListener("click", (e) => { if (!caja.contains(e.target)) abrir(false); });
  pintar();
  return { valor: () => actual };
}
