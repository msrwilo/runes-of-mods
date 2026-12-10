import { icono } from "../piezas.js";
import { t } from "../idioma.js";

export function mostrar(el, seccion) {
  el.innerHTML = `
    <div class="pila">
      <div class="fila">${icono(seccion.icono)}<h1></h1></div>
      <p class="vacio"></p>
    </div>`;
  el.querySelector("h1").textContent = seccion.nombre;
  el.querySelector(".vacio").textContent = t("menu.pendiente", { paso: seccion.paso });
}
