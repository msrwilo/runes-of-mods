# Mapa del código

Para quien quiera modificar Runes Of Mods (persona o IA). Todo el código y sus comentarios están en español.

## Cómo está armado
Una ventana de Windows (WinForms) con un navegador WebView2 adentro. La pantalla es HTML/JS; todo lo que toca el sistema lo hace C#. Hablan por mensajes: la pantalla manda una **orden** (`pedir("zonas.leer")`) y C# contesta con un objeto.

```
src/
  interfaz/                 La pantalla (HTML, CSS, JS). Se copia a app/interfaz al compilar.
    js/app.js               Arranque, menú, píldora de estado, botón de actualización.
    js/puente.js            pedir / enviar / escuchar: el único lado de la pantalla que habla con C#.
    js/pantallas/*.js       Una pantalla por sección (inicio, zonas, tienda, ajustes...).
    js/simulado.js          Datos de ejemplo para abrir la pantalla en un navegador común, sin C#.
    idiomas/*.json          Textos por idioma. es.json manda; los demás deben tener las mismas claves.
  RunesOfMods.Nucleo/       Lo que decide cosas. No depende de WinForms: se prueba sin ventana.
    Ordenes*.cs             El despachador: cada «case "xxx.yyy"» es una orden de la pantalla.
    Puente.cs               La lista de órdenes permitidas (una prueba exige que coincida con la pantalla).
    Actualizador.cs         Actualización desde GitHub (último release → zip → guion que reemplaza app/).
    Servidor/               Encender y apagar servicios y zonas, hablar con el controlador (NetBridge).
    Juego/                  Leer y escribir lo del juego: personajes, tienda, festividades, addons, dificultad.
    Datos/ Permisos/ Preparacion/   Acceso a la base, permiso para controlar servicios, revisión de la instalación.
  RunesOfMods.App/          Lo que sí es WinForms: ventana, bandeja, servicios de Windows, SQL Server real.
  RunesOfMods.Pruebas/      Pruebas con un corredor propio (sin paquetes): un método estático con [Prueba].
herramientas/zonas/         Scripts para poner al día las listas de zonas del GM (ver su LEEME.md).
datos/                      Lo que genera la app al correr (ajustes, bitácora, respaldos). No se sube.
app/                        Lo compilado. No se sube.
```

## Reglas que conviene respetar
- **Respaldo antes de escribir** en la base o en archivos del juego; nada se borra, se mueve a una papelera.
- **Una orden nueva** se agrega en tres sitios: el `case` en `Ordenes*.cs`, su nombre en `Puente.cs` y su uso en la pantalla. La prueba `PuentePruebas.LaInterfazSoloUsaOrdenesPermitidas` avisa si falta uno.
- **Un texto nuevo** va en `es.json` y en los otros tres idiomas (una prueba lo exige). Ver [TRADUCIR.md](../TRADUCIR.md).
- **Pruebas:** `compilar.bat` las corre antes de compilar y no deja instalar si fallan.
- **Nada personal** en el código: sin cuentas, contraseñas ni direcciones.

## Dónde mirar según lo que quieras cambiar
| Quiero... | Mira |
|---|---|
| Una pantalla nueva | `interfaz/js/pantallas/`, `app.js` (SECCIONES), `idiomas/*.json` |
| Que haga algo nuevo con el servidor | `RunesOfMods.Nucleo/Servidor/ControlServidor.cs` |
| Cambiar la tienda | `RunesOfMods.Nucleo/Juego/Tienda.cs` y `Ordenes.TiendaFestividades.cs` |
| Cambiar cómo se actualiza | `Actualizador.cs`, `Ordenes.Actualizacion.cs`, [PUBLICAR.md](PUBLICAR.md) |