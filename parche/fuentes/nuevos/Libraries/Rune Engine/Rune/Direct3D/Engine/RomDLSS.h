// Runes Of Mods B2a (2 dic 2026): base de DLSS/DLAA sobre el dispositivo DirectX 12 de D3D9On12.
// B4 (3 dic 2026): DLAA dibujando.
// Este encabezado no incluye nada de DirectX a proposito: RomDLSS.cpp se compila con las
// cabeceras del SDK de Windows y el resto del motor con las viejas de SDK\dx9, que chocan.
#pragma once

struct IUnknown;

// 1 si el cliente se abrio con el argumento "dlss" o con la clave dlss=1 (solo actua con DirectX 12).
int  RomDLSS_Asked();

// Se llama una vez, con el dispositivo Direct3D 9 ya creado sobre D3D9On12.
// Saca el ID3D12Device, arranca NGX y pregunta si DLSS/DLAA esta disponible.
// Todo queda escrito en rom_dx12.log. Si algo falla, el juego sigue igual.
// Con ancho 0 no hace la prueba de crear una funcion.
void RomDLSS_Startup(IUnknown *d3d9Device, unsigned int width, unsigned int height);

// Se llama antes de soltar el dispositivo Direct3D 9.
void RomDLSS_Shutdown();

// ---- Paso B2b: claves de arranque en client.config.ini, seccion [runes of mods] ----
// "directx 12" = 1 hace lo mismo que el argumento dx12; "dlss" = 1, lo mismo que dlss.
int  RomGfx_StartupKey(const char *clave);
void RomGfx_SetStartupKey(const char *clave, int valor);
int  RomGfx_DX12Asked();
void RomGfx_SetDX12Active(int activo);
int  RomGfx_DX12Active();

// 1 si NGX arranco y dijo que DLSS esta disponible en esta tarjeta y controlador.
int  RomDLSS_Available();

// ---- Paso B4: DLAA dibujando ----
// El motor avisa del dispositivo en cuanto existe sobre DirectX 12 (no arranca nada).
// Asi DLAA se puede encender despues, en vivo, desde el panel.
void RomDLSS_SetDevice(IUnknown *d3d9Device);

// 1 si DLAA esta pedido (clave dlss=1, argumento dlss o encendido desde el panel) y hay DirectX 12.
int  RomDLSS_Wanted();

// Al preparar las transformaciones del mundo (contexto de dibujo principal), una vez por cuadro.
// Recibe la camara del mundo (vista y proyeccion sin vibrar, 16 numeros cada una, por filas).
// Devuelve 1 si este cuadro se dibuja vibrado; entonces *ndcX y *ndcY son el desplazamiento
// que hay que sumar a la proyeccion: columna X += ndcX * columna W; columna Y += ndcY * columna W.
int  RomDLSS_BeginWorld(const float *view16, const float *proj16, float *ndcX, float *ndcY);

// Al terminar de dibujar el mundo y antes de la interfaz: pasa DLAA sobre lo dibujado.
void RomDLSS_EndWorld();

// Antes de reiniciar el dispositivo Direct3D 9 (cambio de tamano de ventana): espera a la tarjeta.
void RomDLSS_BeforeReset();

// Cada vez que se presenta un cuadro.
void RomDLSS_OnPresent();

// Ajustes para el panel y para pruebas. Nombres:
//   "dlaa"       0/1: pedido (se guarda en la clave dlss de client.config.ini)
//   "estado"     solo lectura: 0 apagado, 1 dibujando, 2 pedido pero sin DirectX 12, 3 no se pudo
//   "ms"         solo lectura: centesimas de milisegundo de procesador por cuadro (media reciente)
//   "jx", "jy"   signo de la vibracion que se le dice a NVIDIA (1, -1; 0 = sin vibracion)
//   "mv"         signo de los vectores de movimiento (1, -1; 0 = vectores en cero)
//   "exposicion" 0/1: exposicion automatica de NVIDIA
//   "preset"     0 = el de NVIDIA; 1 a 15 = modelo A a O
//   "fijo"       diagnostico: N = la imagen se corre N pixeles a la derecha y N/2 hacia abajo, sin DLAA
//   "constante"  diagnostico: N = vibracion constante de N/4 de pixel en los dos ejes, con DLAA.
//                Con el signo bien, DLAA deja la imagen en su sitio; con el signo mal, la corre el doble.
int  RomDLSS_Get(const char *nombre);
void RomDLSS_Set(const char *nombre, int valor);
int  RomDLSS_FrameJitter(float *ndcX, float *ndcY);	// 1 si este cuadro lleva vibracion; para los contextos del agua

// ---- Atmosfera (5 dic 2026): rayos del sol, neblina con brillo de las luces y haces de templo ----
// Se pinta en el dibujo final de DLAA (solo con DLAA encendido). El motor llama a estas funciones
// EN CADA CUADRO, antes de RomDLSS_EndWorld (por ejemplo al final de RomLuces_Elige). Lo que deje de
// avisarse mas de 3 cuadros se apaga solo. Ninguna toca la tarjeta: solo guardan numeros.
//
// Direccion HACIA el sol o la luna en el mundo (la de RomSombra_Arco). esLuna: 1 de noche. fuerza: 0 a 1
// (0 = sin astro). De dia saca rayos entre los arboles; de noche, el resplandor de la luna.
void RomDLSS_Astro(float haciaX, float haciaY, float haciaZ, int esLuna, float fuerza);
// noche: RomSombra_Noche(). perfil: 0 exterior, 1 cueva, 2 templo. interior: g_romInterior. nublado: g_romClima.nublado.
void RomDLSS_Ambiente(float noche, int perfil, int interior, float nublado);
// Las luces de punto del cuadro: RomDLSS_Luces(g_romLuces.pos, g_romLuces.col, g_romLuces.n). Hasta 12.
void RomDLSS_Luces(const float *pos4, const float *col4, int n);
// Haz de luz (tronco de cono) del punto 1, por donde entra la luz, al punto 2, donde cae. i = 0 a 3.
// intensidad: 0.02 es lo calibrado para el domo de Kalin; 0 lo apaga.
void RomDLSS_HazN(int i, float x1, float y1, float z1, float radio1, float x2, float y2, float z2, float radio2, float intensidad, float r, float g, float b);
// La de antes: cilindro vertical. Es el haz 0 de RomDLSS_HazN.
void RomDLSS_Haz(float x, float yAbajo, float z, float radio, float yArriba, float intensidad, float r, float g, float b);
// Ajustes de la atmosfera con RomDLSS_Get / RomDLSS_Set (se guardan en client.config.ini, [runes of mods]):
//   "atm"         0/1: toda la atmosfera (clave "atm")
//   "atm:rayos"   0 a 400, 100 = normal: rayos del sol y de la luna (clave "atm rayos")
//   "atm:niebla"  0 a 400: neblina de noche y de templo (clave "atm niebla")
//   "atm:brillo"  0 a 400: brillo alrededor de las luces de punto (clave "atm brillo")
//   "atm:haces"   0 a 400: haces de luz (clave "atm haces")
//   "atm:cielo"   1 a 5000: millonesimas de profundidad bajo 1 que ya cuentan como cielo (clave "atm cielo")
//   "atm:depura"  0/1: se ve solo lo que agrega la atmosfera, sobre negro (no se guarda)

// 4 dic 2026: prueba que adaptador de DirectX 12 pinta con D3D9On12. Devuelve un ID3D12Device (con referencia)
// para pasarselo a Direct3DCreate9On12, o NULL si sirve el que escoge Windows. crearFn = Direct3DCreate9On12.
IUnknown *RomDX12_ElegirDispositivo(void *crearFn);

// ---- Presentar con cadena propia de DirectX 12 (23 dic 2026); ver el final de RomDLSS.cpp ----
int  RomDX12_Presenta(IUnknown *dev9, IUnknown *superficie, void *ventana, int espera);	// 1 = ya se presento
void RomDX12_PresentaEspera();		// antes de reiniciar el dispositivo Direct3D 9
void RomDX12_PresentaSuelta();		// antes de soltar el dispositivo Direct3D 9
