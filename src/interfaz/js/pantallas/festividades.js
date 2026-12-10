import { icono, estado, hoja, aviso, selector } from "../piezas.js";
import { pedir } from "../puente.js";
import { t, fecha } from "../idioma.js";

// Festividades (M7): cada festividad de cajón se enciende, se apaga o sigue las fechas. El efecto real está en
// disabletag_es.ini y el servidor solo lo lee al arrancar: por eso cada cambio avisa que pide reiniciar.
const MODOS = ["apagada", "encendida", "fecha"];

const dia = (mesDia) => fecha(new Date(2024, mesDia[0] - 1, mesDia[1]), { day: "numeric", month: "long" });

export async function mostrar(el, seccion) {
  el.innerHTML = `
    <div class="pila festividades">
      <div class="fila"><span data-icono></span><h1></h1></div>
      <p class="secundario" data-explica></p>
      <div data-aviso></div>
      <div data-lista><div class="fila">${icono("loader-2", "gira")}<span class="secundario"></span></div></div>
    </div>`;
  el.querySelector("[data-icono]").innerHTML = icono(seccion.icono);
  el.querySelector("h1").textContent = t("festi.titulo");
  el.querySelector("[data-explica]").textContent = t("festi.explica");
  el.querySelector("[data-lista] .secundario").textContent = t("comun.revisando");

  const refrescar = async () => {
    const r = await pedir("festividades.leer");
    if (!el.isConnected) return;
    pintar(el, r, refrescar);
  };
  refrescar();
}

function pintar(el, r, refrescar) {
  const lista = el.querySelector("[data-lista]");
  const avisoEl = el.querySelector("[data-aviso]");
  avisoEl.innerHTML = "";
  if (!r.ok || !r.hayArchivo) {
    lista.innerHTML = `<div class="vacio pila centro">${icono("alert-triangle", "grande")}<h2></h2><p class="secundario"></p></div>`;
    lista.querySelector("h2").textContent = t("festi.sinArchivo.titulo");
    lista.querySelector("p").textContent = r.ok ? t("festi.sinArchivo.explica", { archivo: r.archivo }) : r.frase ?? "";
    return;
  }
  if (r.pendienteReinicio || r.servidorEncendido) {
    avisoEl.innerHTML = `<div class="fila nota">${estado("aviso", t("aviso.aviso"))}<span class="frase"></span></div>`;
    avisoEl.querySelector(".frase").textContent = t(r.pendienteReinicio ? "festi.aviso.reinicio" : "festi.aviso.servidor");
  }
  lista.innerHTML = `<div class="rejilla"></div>`;
  const rejilla = lista.firstElementChild;
  for (const f of r.festividades) rejilla.append(tarjeta(f, refrescar));
}

function tarjeta(f, refrescar) {
  const div = document.createElement("div");
  div.className = "tarjeta festividad";
  div.innerHTML = `
    <div class="fila entre">
      <div class="fila">${icono("calendar-event")}<strong data-nombre></strong></div>
      <span data-estado></span>
    </div>
    <div data-modo></div>
    <p class="secundario" data-ventana></p>
    <div class="fila nota" data-distinto hidden>${estado("aviso", t("aviso.aviso"))}<span class="frase"></span></div>`;
  const $ = (s) => div.querySelector(s);
  const nombre = t(`festi.n${f.etiqueta}`);
  $("[data-nombre]").textContent = nombre;
  $("[data-estado]").innerHTML = f.encendida === null
    ? estado("apagado", t("festi.estado.noEsta"))
    : f.encendida ? estado("exito", t("festi.estado.encendida")) : estado("apagado", t("festi.estado.apagada"));

  const opciones = MODOS.filter((m) => m !== "fecha" || f.porFechaDisponible).map((m) => ({ valor: m, texto: t(`festi.modo.${m}`) }));
  selector($("[data-modo]"), {
    etiqueta: t("festi.modo.label"),
    opciones,
    valor: f.modo,
    alCambiar: (nuevo) => cambiar(f, nombre, nuevo, refrescar),
  });

  const v = $("[data-ventana]");
  if (f.ventana) {
    v.textContent = `${t("festi.ventana", { desde: dia(f.ventana.desde), hasta: dia(f.ventana.hasta) })} · ${t(f.dentroDeLaVentana ? "festi.ventana.dentro" : "festi.ventana.fuera")}`;
  } else v.remove();

  const botonFechas = document.createElement("button");
  botonFechas.className = "boton secundario";
  botonFechas.innerHTML = `${icono("calendar-event")}<span>${t(f.ventana ? "festi.fechas.boton" : "festi.fechas.poner")}</span>`;
  botonFechas.addEventListener("click", () => cambiarFechas(f, nombre, refrescar));
  $("[data-modo]").after(botonFechas);

  if (!f.coincide && f.encendida !== null) {
    const d = $("[data-distinto]");
    d.hidden = false;
    d.querySelector(".frase").textContent = t("festi.distinto");
    const b = document.createElement("button");
    b.className = "boton secundario";
    b.textContent = t("festi.aplicar");
    b.addEventListener("click", () => cambiar(f, nombre, f.modo, refrescar, true));
    d.append(b);
  }
  return div;
}

async function cambiar(f, nombre, modo, refrescar, siempre = false) {
  const si = await hoja({
    titulo: t("festi.confirmar.titulo", { nombre }),
    frase: t("festi.confirmar.frase", { nombre, modo: t(`festi.modo.${modo}`) }),
    confirmar: t("festi.confirmar.boton"),
    tipo: "principal",
  });
  if (!si) { refrescar(); return; }   // se repinta para que el selector vuelva a lo que de verdad hay
  const r = await pedir("festividades.guardar", { etiqueta: f.etiqueta, modo });
  aviso(r.ok ? "exito" : "peligro", r.frase);
  refrescar();
}

// Fechas propias de una festividad (5 dic 2026, Wilo): desde y hasta, por día y mes; el año no cuenta y puede cruzar el fin de año.
async function cambiarFechas(f, nombre, refrescar) {
  const w = f.ventana ?? { desde: [12, 1], hasta: [12, 31] };
  const caja = document.createElement("div");
  caja.className = "ajustes-zona";
  const campo = (id, rotulo, par) => `
    <div class="campo">
      <label>${rotulo}</label>
      <div class="fila">
        <input id="${id}-dia" type="number" inputmode="numeric" min="1" max="31" step="1" value="${par[1]}" aria-label="${t("festi.fechas.dia")}">
        <span class="secundario">${t("festi.fechas.dia")}</span>
        <input id="${id}-mes" type="number" inputmode="numeric" min="1" max="12" step="1" value="${par[0]}" aria-label="${t("festi.fechas.mes")}">
        <span class="secundario">${t("festi.fechas.mes")}</span>
      </div>
    </div>`;
  caja.innerHTML = `${campo("fe-d", t("festi.fechas.desde"), w.desde)}${campo("fe-h", t("festi.fechas.hasta"), w.hasta)}
    <p class="pista">${t("festi.fechas.pista")}</p>`;
  const cierra = f.fechasPropias || (!f.fechasDeCajon && f.ventana);
  const r = await hoja({
    titulo: t("festi.fechas.titulo", { nombre }),
    frase: t("festi.fechas.explica"),
    confirmar: t("festi.fechas.guardar"),
    tipo: "principal",
    contenido: caja,
    otro: cierra ? t(f.fechasDeCajon ? "festi.fechas.restablecer" : "festi.fechas.quitar") : null,
  });
  if (!r) return;
  const n = (id) => Number(caja.querySelector(`#${id}`).value);
  const datos = r === "otro"
    ? { etiqueta: f.etiqueta, restablecer: true }
    : { etiqueta: f.etiqueta, diaDesde: n("fe-d-dia"), mesDesde: n("fe-d-mes"), diaHasta: n("fe-h-dia"), mesHasta: n("fe-h-mes") };
  const res = await pedir("festividades.fechas", datos);
  aviso(res.ok ? "exito" : "peligro", res.frase);
  refrescar();
}
