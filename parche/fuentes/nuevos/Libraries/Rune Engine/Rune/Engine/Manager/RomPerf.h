// Runes Of Mods B3 (2 dic 2026): medidor de tirones y ajustes contra tirones.
// No incluye nada del motor ni de DirectX: se puede incluir desde cualquier archivo.
//
// Medidor: con el argumento "perflog" o la clave "perf log" de [runes of mods] en
// client.config.ini (1 = cuadros de mas de 30 ms; otro numero = ese umbral en ms), escribe en
// rom_perf.log cada cuadro lento con lo que se cargo dentro de el, y un resumen cada 10 s.
#pragma once

// 1 si el medidor esta encendido.
int  RomPerf_On();

// Marca dentro del cuadro. 0 = empieza un cuadro nuevo (cierra el anterior).
// 1 a 7 = fin de una seccion (ver nombres en RomPerf.cpp).
void RomPerf_Mark(int seccion);

// Texto libre que sale en el cuadro en curso (por ejemplo "hechizo 490123").
void RomPerf_Note(const char *tipo, const char *nombre);

// Medida a mano, para sitios que se repiten miles de veces por cuadro (cada orden de dibujo):
//   long long t0 = RomPerf_On() ? RomPerf_Ticks() : 0;  ...
//   if(t0 && RomPerf_Over(t0, 2.0f)) RomPerf_Since("dibujar", nombre, t0);
long long RomPerf_Ticks();
int  RomPerf_Over(long long t0, float ms);
void RomPerf_Since(const char *tipo, const char *nombre, long long t0);

// Contadores por cuadro (solo desde el hilo que dibuja). Salen en cada cuadro lento y, sumados, en el resumen.
// 0 = bufer de vertices vuelto a llenar, 1 = bufer de indices vuelto a llenar,
// 2 = bufer creado, 3 = bufer cambiado por uno nuevo en vez de bloquearlo.
void RomPerf_Count(int cual, int bytes);

// 1 = cuando hay que volver a llenar un bufer fijo que la tarjeta puede estar usando, se cambia por
// uno nuevo en vez de bloquearlo (bloquearlo hace esperar a la tarjeta: es un tiron). Clave "buffer rename".
int  RomPerf_BufferRename();

// 1 = los buferes que el juego rellena en cada cuadro (interfaz, particulas) se crean en memoria del
// programa (D3DPOOL_MANAGED) y no en la tarjeta. Medido el 2 dic 2026: con DXVK, bloquear uno de la tarjeta
// con DISCARD entra al controlador de NVIDIA y tarda de 1 a 15 ms, dos veces por cuadro.
// Clave "dynamic buffers in memory" (por defecto 1). Actua al reiniciar el juego.
int  RomPerf_DynManaged();

// Mide lo que dura un bloque y lo apunta en el cuadro en curso.
struct RomPerfScope
{
	RomPerfScope(const char *tipo, const char *nombre);
	~RomPerfScope();

	const char	*m_tipo;
	char		m_nombre[120];
	long long	m_t0;
	int			m_on;
};

// ---- Ajustes contra tirones (se cambian en vivo desde el panel /graficos) ----
// "cache":    segundos que un efecto o textura sin usar se queda en memoria (original: 20).
// "precarga": 1 = cargar en otro hilo, por adelantado, los efectos de los hechizos conocidos.
// "bufer":    1 = no bloquear buferes fijos en uso (ver RomPerf_BufferRename).
// "medidor":  1 si el medidor esta encendido (solo lectura).
int  RomPerf_Get(const char *nombre);
void RomPerf_Set(const char *nombre, int valor);
int  RomPerf_CacheMs();		// lo que usa el recolector del motor
