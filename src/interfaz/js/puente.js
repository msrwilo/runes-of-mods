// Habla con el programa (C#) por mensajes de WebView2. Solo órdenes de la lista cerrada del núcleo.
import { simular } from "./simulado.js";

const web = window.chrome?.webview;
const oyentes = new Map();

function repartir(m) {
  if (!m || typeof m.orden !== "string") return;
  for (const f of [...(oyentes.get(m.orden) ?? [])]) f(m);
}

web?.addEventListener("message", (e) => repartir(e.data));

export const hayPrograma = Boolean(web);

export function enviar(orden, datos) {
  const m = datos === undefined ? { orden } : { orden, datos };
  if (web) web.postMessage(m);
  else simular(m, repartir).then(repartir);   // vista previa en un navegador: datos de muestra
}

export function escuchar(orden, f) {
  if (!oyentes.has(orden)) oyentes.set(orden, []);
  oyentes.get(orden).push(f);
  return () => oyentes.set(orden, oyentes.get(orden).filter((x) => x !== f));
}

/** Manda una orden y espera su respuesta (la que llega con la misma «orden»). */
export function pedir(orden, datos, respuesta = orden) {
  return new Promise((resolver) => {
    const quitar = escuchar(respuesta, (m) => { quitar(); resolver(m); });
    enviar(orden, datos);
  });
}
