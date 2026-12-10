# Pendientes conocidos

Honestos y sin adornos, para quien continúe.

- **Instalación guiada para otra PC** (SQL Server Express, restaurar las bases, carpeta del servidor aparte de la del juego, nombres de zona en el idioma de la app): hoy la app supone una instalación ya hecha. Está planeada, no construida.
- **`compilar.bat` como marcador de raíz:** la app lo busca para saber dónde vive. Conviene cambiarlo por otra señal.
- **Sin probar en el juego real:** tienda, festividades, personajes (0.12 a 0.15) y la ventana de dificultad de mazmorras. Las pantallas se probaron con datos falsos y pruebas automáticas, no con jugadores.
- **Mazmorras que no abren:** el teletransporte al hogar o al gremio, y algunas entradas de mazmorra, no escriben el pedido de zona que la app espera (`Server\ZoneRequest`), así que la zona no se abre sola. La causa probable está en el C++ del servidor (`_ChangeZoneDelay`). Sin verificar.
- **Seguridad:** el servidor trae `GMCommand = 1` y `DisableGMPassword = 1`, y sus direcciones son locales. Revísalo antes de dejar entrar a otras personas.