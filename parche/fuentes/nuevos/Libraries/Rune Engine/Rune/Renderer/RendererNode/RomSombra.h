#pragma once

// Runes Of Mods S2 (3 dic 2026): sombras del sol con un mapa de sombras.
// Cada cuadro, lo que el juego manda dibujar al contexto principal se vuelve a mandar a un contexto
// propio, visto desde el sol con una camara ortografica centrada en el personaje. Ahi los sombreadores
// de modelo 3 (RomLuz.h) escriben solo la distancia al sol. Despues, al dibujar el mundo, cada pixel
// compara su distancia con la del mapa y se oscurece si algo lo tapa.
// La implementacion esta al final de RuRendererNode_RenderContext.cpp.

class IRuTexture;
class IRuShader;
class CRuEntity;
class CRuCamera;
class CRuRendererNode_RenderContext;

struct RomSombraEstado
{
	int			pedida;			// ajuste "sunshadow:enable"
	int			lista;			// este cuadro hay mapa valido
	int			enPasada;		// ahora mismo se esta dibujando el mapa
	int			tam;			// lado del mapa en pixeles
	int			depura;			// ajuste "pixellight:debug": 1 normales, 2 solo la sombra
	int			sombreadores;	// cuantos sombreadores tienen su pareja de sombra lista
	int			fallas;			// cuantos fallaron al compilar
	float		radio;			// medio lado del cuadro que cubre el mapa, en unidades del mundo
	float		fuerza;			// 0 a 1: cuanto oscurece
	float		sesgo;			// margen de profundidad contra el moteado
	float		matriz[16];		// mundo -> recorte de la luz, por columnas (4 registros)
	float		sol[4];			// direccion hacia el sol en el mundo; w = 1 si hay sol
	float		solBrillo;
	IRuTexture*	mapa;
	float		variacion;		// M5: cuanto se rompe la repeticion del suelo (0 = apagado, 1 = normal)
	float		relieve;		// S4: altura del relieve sacado de la textura, en unidades del mundo (0 = apagado)
};

extern RomSombraEstado g_romSombra;

// Runes Of Mods S3 (3 dic 2026): fuentes de luz. Cada efecto de particulas luminoso que se dibuja se apunta
// como candidato; al final de preparar el cuadro se eligen las mas cercanas al personaje.
#define ROM_LUCES_MAX 12
extern float g_romOscuridad;	// C2: cuanto oscurece la noche (0 a 1), ajuste "daynight:darkness"
extern int g_romInterior;		// C2: la camara esta dentro de un interior cerrado (casas con portales)
extern float g_romDimSI;		// etapa 2: 1 si el objeto que se dibuja no es fuente de luz (su luz propia se baja de noche y en cuevas)
extern float g_romCuevaK;
extern float g_romVentana;
extern int g_romEmisor;		// etapa 2: solo la parte de cueva de la oscuridad (0 a 1)
float RomOscuridad();		// etapa 2: oscuridad total (la mayor entre la noche y la cueva de mazmorra), 0 a 1
void RomCueva_Zona(int zona);	// etapa 2: la zona actual es una mazmorra si esta en la lista
struct RomLucesEstado
{
	int			pedidas;					// ajuste "pointlight:enable"
	int			n;							// cuantas hay este cuadro
	float		pos[ROM_LUCES_MAX * 4];		// x, y, z en el mundo; w = 1 / alcance
	float		col[ROM_LUCES_MAX * 4];		// color ya multiplicado por la fuerza
};
extern RomLucesEstado g_romLuces;
void	RomLuces_Agrega(const void *quien, const char *nombre, float x, float y, float z, float radio, float r, float g, float b);
void	RomLuces_Elige();

// Runes Of Mods S5 (3 dic 2026): hora del mundo y arco del sol.
// minuto: 0 a 240 (amanecer 0-30, dia 30-120, atardecer 120-150, noche 150-240); lo pone el cliente en cada cuadro.
void	RomSombra_Hora(float minuto);
// Devuelve 1 y la direccion hacia el sol (o la luna) si el ajuste "daynight:sunarc" esta encendido y se sabe la hora.
int		RomSombra_Arco(float *hacia);
// 0 = pleno dia, 1 = noche cerrada (sube en el atardecer y baja en el amanecer). 0 si no se sabe la hora.
float	RomSombra_Noche();

// Runes Of Mods S6 (3 dic 2026): clima. Lo actualiza RomSombra_Preparar en cada cuadro.
struct RomClimaEstado
{
	int			tipo;			// ajuste "weather:type": 0 despejado, 1 lluvia, 2 nieve, 3 al azar
	float		fuerza;			// ajuste "weather:strength", 0 a 1
	float		lluvia;			// cuanto llueve ahora (0 a 1), con transicion
	float		nieve;			// cuanto nieva ahora
	float		mojado;			// 0 a 1: sube mientras llueve, se seca despues
	float		cubierta;		// 0 a 1: nieve acumulada
	float		nublado;		// 0 a 1: apaga el sol y acerca la niebla
	float		px[8];			// registros c51 y c52 del pixel: (cubierta, mojado, lluvia, 0) y (camara x, y, z, 0)
};
extern RomClimaEstado g_romClima;
void	RomClima_Dibuja();		// lluvia y nieve sobre el mundo ya dibujado (RuEngineD3D.cpp)

// Runes Of Mods S7 (3 dic 2026): oclusion ambiental (RomAO, al final de RuEngineD3D.cpp).
struct RomAOEstado
{
	int			pedida;			// ajuste "ssao:enable"
	int			depura;			// ajuste "ssao:debug": 1 = se ve solo la oclusion
	int			hayProfundidad;	// la profundidad del mundo es una textura legible
	float		fuerza;			// ajuste "ssao:strength" / 100
	float		radio;			// en unidades del mundo (ajuste "ssao:radius": 100 = 10 unidades)
	float		lejos;			// plano lejano de la camara del mundo
	float		proy[4];		// de la proyeccion: m22, m32, 1/m00, 1/m11
};
extern RomAOEstado g_romAO;
void	RomAO_Dibuja();
void	RomAO_Libera();
void	RomAO_ProfundidadNueva(void *dispositivo, void **superficie);

void	RomSombra_SolReinicia();
void	RomSombra_Sol(float haciaX, float haciaY, float haciaZ, float brillo);
void	RomSombra_Candidato(CRuEntity *raiz, CRuCamera *camara);
void	RomSombra_Preparar();
int		RomSombra_EsContexto(const CRuRendererNode_RenderContext *contexto);
int		RomSombra_Proyecta(IRuShader *sombreador);
void	RomSombra_Log(const char *texto);
