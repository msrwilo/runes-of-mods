# Traducir Runes Of Mods / Translating Runes Of Mods

*English below.*

## Español

Todos los textos de la aplicación están en `src/interfaz/idiomas/`, un archivo por idioma:

```
src/interfaz/idiomas/
  es.json   ← español: el idioma base, siempre completo
  en.json   ← inglés
  ru.json   ← ruso (traducido por IA, sin revisar)
  zh.json   ← chino simplificado (traducido por IA, sin revisar)
```

Cada archivo es una lista de `"clave": "texto"`. **La clave no se traduce; solo el texto de la derecha.**

```json
"conexiones.nadie": "Nadie conectado",
"conexiones.varios": "{n} conectados",
```

### Agregar un idioma
1. Copia `es.json` con el código del idioma como nombre: `ru.json`, `zh.json`, `pt-BR.json`, `fr.json`…
2. Cambia `"idioma.nombre"` por el nombre del idioma **en ese idioma** (`"Русский"`, `"中文"`). Así aparece en Ajustes.
3. Traduce los textos. Reglas:
   - No cambies las claves ni borres las comillas, comas o llaves.
   - Lo que va entre llaves (`{n}`, `{hora}`, `{cuenta}`) se queda igual: el programa lo cambia por un número o un nombre. Puedes moverlo de lugar dentro de la frase.
   - Si no sabes traducir algo, borra ese renglón: el programa usará el español.
4. Compila con `compilar.bat`. Las pruebas revisan que el archivo sea válido, que no tenga claves inventadas y que no se haya perdido ningún `{…}`. Si algo está mal, `datos\compilacion\ultima.txt` dice qué clave revisar.
5. El idioma nuevo aparece solo en **Ajustes → Idioma**. No hay que tocar código.

### Traducir con una IA
Pega esto en tu IA junto con el contenido de `es.json`:

> Traduce este archivo JSON de una aplicación de escritorio al **[idioma]**. Es un lanzador para un servidor privado de Runes of Magic; quien lo usa no es técnico, así que usa frases cortas y claras. Reglas: no cambies ninguna clave (lo de la izquierda); traduce solo los textos; deja exactamente igual todo lo que esté entre llaves, como `{n}` o `{hora}`; conserva «Runes Of Mods» sin traducir; cambia el valor de `"idioma.nombre"` por el nombre del idioma escrito en ese idioma. Devuelve solo el JSON completo y válido.

Revisa el resultado antes de guardarlo: las IA a veces traducen una clave o una palabra entre llaves. Las pruebas de `compilar.bat` lo detectan.

### Para quien programa
- En la ventana (JavaScript): `t("clave", { nombre: valor })`, de `src/interfaz/js/idioma.js`.
- En el programa (C#): `Tx.T("clave", ("nombre", valor))` (usa el idioma elegido; `Tx.Unir(lista)` une con «y»), de `src/RunesOfMods.Nucleo/Textos.cs`.
- Toda clave nueva se escribe primero en `es.json` y luego en `en.json`. Nada de texto fijo en el código.
- Todo texto que ve la persona ya va en claves. Solo quedan en español los detalles técnicos de la bitácora, la lista de novedades y los nombres de zonas (paso 11).
- Ruso y chino usan fuentes de Windows (Segoe UI, Microsoft YaHei) porque Atkinson Hyperlegible no trae esos alfabetos.

## English

All the app's texts live in `src/interfaz/idiomas/`, one file per language. Each file is a list of `"key": "text"`. **Never translate the key, only the text on the right.**

### Adding a language
1. Copy `es.json` and name it with the language code: `ru.json`, `zh.json`, `pt-BR.json`, `fr.json`…
2. Set `"idioma.nombre"` to the language's name **in that language** (`"Русский"`, `"中文"`). That's how it shows up in Settings.
3. Translate the texts. Keep keys, quotes, commas and braces as they are. Anything in braces (`{n}`, `{hora}`, `{cuenta}`) must stay exactly the same; you may move it within the sentence. If you're unsure about a line, delete it and Spanish will be used.
4. Build with `compilar.bat`. The tests check that the file is valid, has no unknown keys and keeps every `{…}`.
5. The new language appears in **Settings → Language** by itself. No code changes needed.

### Translating with an AI
Paste the prompt from the Spanish section above (it works in any language) together with the contents of `es.json` or `en.json`, then check the result before saving it.
