# Pendientes conocidos

Honestos y sin adornos, para quien continúe.

- **Instalación guiada para otra PC** (SQL Server Express, restaurar las bases, carpeta del servidor aparte de la del juego, nombres de zona en el idioma de la app): hoy la app supone una instalación ya hecha. Está planeada, no construida.
- **`compilar.bat` como marcador de raíz:** la app lo busca para saber dónde vive. Conviene cambiarlo por otra señal.
- **Sin probar en el juego real:** tienda, festividades, personajes (0.12 a 0.15) y la ventana de dificultad de mazmorras. Las pantallas se probaron con datos falsos y pruebas automáticas, no con jugadores.
- **Zonas que abren solas:** hecho en el servidor el 23 dic 2026 (casa, gremio, hogar, mazmorras y campos de batalla; ver `parche/README.md`). Hace falta el `Zone.exe` y el `Master.exe` del paquete del foro.
- **Seguridad:** el servidor trae `GMCommand = 1` y `DisableGMPassword = 1`, y sus direcciones son locales. Revísalo antes de dejar entrar a otras personas.