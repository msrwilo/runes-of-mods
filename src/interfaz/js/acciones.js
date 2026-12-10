// Acciones que se piden desde más de un lugar: el botón de Inicio y el menú de la bandeja (paso 9, tanda B).
import { hoja, aviso } from "./piezas.js";
import { pedir, escuchar, enviar } from "./puente.js";
import { t, unir } from "./idioma.js";

/** Hoja «Apagar todo» y, si se confirma, apagar (flujo, Hoja «Apagar todo»). Devuelve true si empezó a apagar. */
export async function apagarTodo() {
  const si = await hoja({ titulo: t("apagar.titulo"), frase: await fraseApagar(), confirmar: t("apagar.titulo") });
  if (!si) return false;
  const r = await pedir("servidor.apagar");
  if (!r.ok) aviso("aviso", r.frase);
  return r.ok;
}

// Texto de la hoja «Apagar todo» según quién está y si el juego sigue abierto.
async function fraseApagar() {
  const a = await pedir("servidor.antesDeApagar");
  const n = a.invitados?.length ?? 0;
  const nombres = unir(a.invitados ?? []);
  let frase = n
    ? t(n === 1 ? "apagar.unoJuega" : "apagar.variosJuegan", { nombres })
    : t("apagar.nadie");
  if (a.juegoAbierto) frase += " " + t("apagar.juegoAbierto");
  if (a.seSabe === false) frase += " " + t("apagar.noSeSabe");
  return frase;
}

let saliendo = false;

/**
 * «Salir» desde la bandeja con algo encendido (flujo, Bandeja): Apagar y salir, Salir y dejar encendido o Cancelar.
 * «Apagar y salir» espera a que todo quede apagado; si algo falla, no sale y lo dice.
 */
export async function salirConHoja() {
  if (saliendo) return;
  const r = await hoja({
    titulo: t("salir.titulo"),
    frase: t("salir.frase"),
    confirmar: t("salir.apagar"),
    otro: t("salir.dejar"),
    cancelar: t("comun.cancelar"),
    ancha: true,
  });
  if (r === "otro") return enviar("app.salir");
  if (r !== true) return;

  const estado = await pedir("servidor.estado");
  if (estado.estado === "apagado") return enviar("app.salir");
  const ok = await pedir("servidor.apagar");
  if (!ok.ok) return aviso("aviso", ok.frase);

  saliendo = true;
  aviso("info", t("salir.apagando"));
  const quitar = escuchar("servidor.progreso", (p) => {
    if (p.estado === "apagado") { quitar(); enviar("app.salir"); }
    else if (p.estado === "aviso") { quitar(); saliendo = false; aviso("peligro", t("salir.noApago")); }
  });
}
