// Runes Of Mods B2a (2 dic 2026): base de DLSS/DLAA sobre el dispositivo DirectX 12 de D3D9On12.
// Runes Of Mods B4 (3 dic 2026): DLAA dibujando.
//
// Que hace: con DirectX 12 (argumento dx12 o clave "directx 12") y DLAA pedido (argumento dlss,
// clave dlss=1 o el renglon del panel), en cada cuadro:
//   1. El motor dibuja el mundo con la camara movida una fraccion de pixel (vibracion; la
//      pide RomDLSS_BeginWorld desde CRuRendererNode_RenderContext::SetupAllTransforms).
//   2. Al terminar el mundo y antes de la interfaz (RomDLSS_EndWorld), se sacan el color y la
//      profundidad como texturas DirectX 12, se copian, se calculan los vectores de movimiento
//      de la camara con la profundidad y las matrices de este cuadro y del anterior, se llama
//      a DLAA de NVIDIA y el resultado se dibuja de vuelta en el mismo destino.
//   3. La interfaz se dibuja despues, encima y sin tocar.
//
// Limites conocidos: los vectores de movimiento son solo de camara (lo que se mueve por su
// cuenta, como personajes y particulas, puede dejar algo de estela).
//
// Este archivo se compila solo con las cabeceras del SDK de Windows y las de NGX
// (ver AdditionalIncludeDirectories de este archivo en "Rune Engine D3D.vcxproj").

#include <windows.h>
#include <stdio.h>
#include <stdarg.h>
#include <string.h>
#include <math.h>
#include <d3d12.h>
#include <d3d9on12.h>
#include <d3dcompiler.h>
#include <dxgi1_5.h>

#include "nvsdk_ngx.h"
#include "nvsdk_ngx_helpers.h"

#include "RomDLSS.h"

#pragma comment(lib, "nvsdk_ngx_d.lib")

// Identificador propio del proyecto para NGX (inventado; NVIDIA no lo asigno).
static const char *ROM_NGX_PROJECT_ID = "6f0b6c1e-52d4-4f6e-9a3b-524f4d443132";

static IUnknown					*s_devUnknown = NULL;		// sin referencia: solo para arrancar tarde
static IDirect3DDevice9			*s_dev9 = NULL;
static IDirect3DDevice9On12		*s_dev9On12 = NULL;
static ID3D12Device				*s_dev12 = NULL;
static ID3D12CommandQueue		*s_queue = NULL;
static NVSDK_NGX_Parameter		*s_caps = NULL;
static bool						s_ngxStarted = false;
static bool						s_ngxTried = false;
static bool						s_dlssAvailable = false;

static void Log(const char *formato, ...)
{
	char texto[1024];
	va_list args;
	va_start(args, formato);
	_vsnprintf(texto, sizeof(texto) - 1, formato, args);
	va_end(args);
	texto[sizeof(texto) - 1] = 0;

	FILE *f = fopen("rom_dx12.log", "a");
	if(f)
	{
		SYSTEMTIME t;
		GetLocalTime(&t);
		fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d [dlss] %s\n", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, texto);
		fclose(f);
	}
}

// ---- Claves de arranque en client.config.ini, seccion [runes of mods] (paso B2b) ----
// Se leen con las funciones de Windows, antes de que exista el motor. El cliente conserva
// las claves que no conoce al guardar el archivo.
static bool s_dx12Active = false;

// ---- Atmosfera (5 dic 2026): rayos del sol, neblina con brillo de las luces y haces de templo ----
// El motor avisa en cada cuadro (RomDLSS_Astro, RomDLSS_Ambiente, RomDLSS_Luces, RomDLSS_HazN) y el
// dibujo final de DLAA lo pinta encima de la imagen ya limpia. Todo caduca solo: lo que lleve mas de
// ROM_ATM_VIDA cuadros sin avisarse se toma como apagado (asi nada se queda pegado al cambiar de zona).
#define ROM_ATM_LUCES	12
#define ROM_ATM_HACES	4
#define ROM_ATM_VIDA	3
#define ROM_ATM_FLOATS	(42 * 4)		// tamano del cbuffer A del sombreador, en numeros
static unsigned int s_presentCount = 0;

struct RomAtmHaz { float a[4], b[4], c[4]; unsigned int sello; };	// arriba + radio, abajo + radio, color + intensidad
static RomAtmHaz	s_atmHaz[ROM_ATM_HACES];
static float		s_astro[3] = { 0.0f, 1.0f, 0.0f }, s_astroFuerza = 0.0f;
static int			s_astroLuna = 0;
static unsigned int	s_astroSello = 0;
static float		s_ambNoche = 0.0f, s_ambNublado = 0.0f;
static int			s_ambPerfil = 0, s_ambInterior = 0;
static unsigned int	s_ambSello = 0;
static float		s_luzPos[ROM_ATM_LUCES * 4], s_luzCol[ROM_ATM_LUCES * 4];
static int			s_luzN = 0;
static unsigned int	s_luzSello = 0;
// Ajustes (RomDLSS_Get / RomDLSS_Set y client.config.ini): porcentajes, 100 = lo calibrado
static int			s_atmOn = 1, s_atmRayos = 100, s_atmNiebla = 100, s_atmBrillo = 100, s_atmHaces = 100, s_atmCielo = 1, s_atmDepura = 0;

static unsigned int AtmSello()
{
	unsigned int s = s_presentCount + 1;
	return s ? s : 1;
}

static bool AtmVigente(unsigned int sello)
{
	return sello != 0 && (s_presentCount + 1 - sello) <= ROM_ATM_VIDA;
}

// Haz de luz con forma de tronco de cono, del punto 1 (por donde entra la luz) al punto 2 (donde cae).
// i = 0 a 3. intensidad 0 lo apaga. Puede ir inclinado.
void RomDLSS_HazN(int i, float x1, float y1, float z1, float radio1, float x2, float y2, float z2, float radio2, float intensidad, float r, float g, float b)
{
	if(i < 0 || i >= ROM_ATM_HACES)
		return;
	RomAtmHaz &h = s_atmHaz[i];
	h.a[0] = x1; h.a[1] = y1; h.a[2] = z1; h.a[3] = radio1;
	h.b[0] = x2; h.b[1] = y2; h.b[2] = z2; h.b[3] = radio2;
	h.c[0] = r; h.c[1] = g; h.c[2] = b; h.c[3] = intensidad;
	h.sello = intensidad > 0.0f ? AtmSello() : 0;
}

// La de antes (domo de Kalin): cilindro vertical. Ocupa el haz 0.
void RomDLSS_Haz(float x, float yAbajo, float z, float radio, float yArriba, float intensidad, float r, float g, float b)
{
	RomDLSS_HazN(0, x, yArriba, z, radio, x, yAbajo, z, radio, intensidad, r, g, b);
}

// Direccion HACIA el sol o la luna, en el mundo (la misma de RomSombra_Arco / g_romSombra.sol).
// fuerza: 0 a 1 (0 = no hay astro que dibujar).
void RomDLSS_Astro(float haciaX, float haciaY, float haciaZ, int esLuna, float fuerza)
{
	float l = sqrtf(haciaX * haciaX + haciaY * haciaY + haciaZ * haciaZ);
	if(l < 1e-6f || !(fuerza > 0.0f))
	{
		s_astroFuerza = 0.0f;
		s_astroSello = 0;
		return;
	}
	s_astro[0] = haciaX / l; s_astro[1] = haciaY / l; s_astro[2] = haciaZ / l;
	s_astroLuna = esLuna ? 1 : 0;
	s_astroFuerza = fuerza > 1.0f ? 1.0f : fuerza;
	s_astroSello = AtmSello();
}

// noche: 0 pleno dia, 1 noche cerrada. perfil: 0 exterior, 1 cueva, 2 templo. interior: 1 bajo techo cerrado.
// nublado: 0 a 1.
void RomDLSS_Ambiente(float noche, int perfil, int interior, float nublado)
{
	s_ambNoche = noche < 0.0f ? 0.0f : (noche > 1.0f ? 1.0f : noche);
	s_ambPerfil = (perfil == 1 || perfil == 2) ? perfil : 0;
	s_ambInterior = interior ? 1 : 0;
	s_ambNublado = nublado < 0.0f ? 0.0f : (nublado > 1.0f ? 1.0f : nublado);
	s_ambSello = AtmSello();
}

// Las luces de punto del cuadro, tal como estan en g_romLuces: pos = x, y, z, 1 / alcance; col = color por fuerza.
void RomDLSS_Luces(const float *pos4, const float *col4, int n)
{
	if(pos4 == NULL || col4 == NULL || n <= 0)
	{
		s_luzN = 0;
		s_luzSello = 0;
		return;
	}
	if(n > ROM_ATM_LUCES)
		n = ROM_ATM_LUCES;
	memcpy(s_luzPos, pos4, sizeof(float) * 4 * n);
	memcpy(s_luzCol, col4, sizeof(float) * 4 * n);
	s_luzN = n;
	s_luzSello = AtmSello();
}

static bool RomGfx_IniPath(char *ruta)
{
	DWORD n = GetModuleFileNameA(NULL, ruta, MAX_PATH);
	if(n == 0 || n >= MAX_PATH - 24)
		return false;
	char *barra = strrchr(ruta, '\\');
	if(barra == NULL)
		return false;
	strcpy(barra + 1, "client.config.ini");
	return true;
}

int RomGfx_StartupKey(const char *clave)
{
	char ruta[MAX_PATH];
	if(clave == NULL || !RomGfx_IniPath(ruta))
		return 0;
	return (int) GetPrivateProfileIntA("runes of mods", clave, 0, ruta);
}

void RomGfx_SetStartupKey(const char *clave, int valor)
{
	char ruta[MAX_PATH], texto[32];
	if(clave == NULL || !RomGfx_IniPath(ruta))
		return;
	sprintf(texto, "%d", valor);
	WritePrivateProfileStringA("runes of mods", clave, texto, ruta);
}

void RomGfx_SetDX12Active(int activo)
{
	s_dx12Active = (activo != 0);
}

int RomGfx_DX12Active()
{
	return s_dx12Active ? 1 : 0;
}

int RomGfx_DX12Asked()
{
	const char *cmd = GetCommandLineA();
	if(cmd != NULL && strstr(cmd, " dx12") != NULL)
		return 1;
	return RomGfx_StartupKey("directx 12") ? 1 : 0;
}

int RomDLSS_Asked()
{
	const char *cmd = GetCommandLineA();
	if(cmd != NULL && strstr(cmd, " dlss") != NULL)
		return 1;
	return RomGfx_StartupKey("dlss") ? 1 : 0;
}

int RomDLSS_Available()
{
	return s_dlssAvailable ? 1 : 0;
}

// ************************************************************************************************
// Paso B4: DLAA dibujando
// ************************************************************************************************

static int						s_want = -1;				// -1 = sin leer todavia
static bool						s_failed = false;			// algo no se pudo: no se vuelve a intentar solo
static int						s_signJx = 1, s_signJy = 1, s_signMv = 1;
static int						s_autoExposure = 0;
static int						s_preset = 0;
static int						s_const = 0;				// diagnostico: vibracion constante de tantos cuartos de pixel, con DLAA
static int						s_fixed = 0;				// diagnostico: vibracion fija de tantos pixeles y sin DLAA

// Lo que no depende del tamano
static bool						s_pipelineTried = false, s_pipelineOk = false;
static ID3D12CommandAllocator	*s_alloc = NULL;
static ID3D12GraphicsCommandList *s_list = NULL;
static ID3D12Fence				*s_fence = NULL;
static HANDLE					s_event = NULL;
static UINT64					s_fenceValue = 0;
static ID3D12DescriptorHeap		*s_heap = NULL;				// 0 profundidad copiada, 1 vectores, 2 profundidad R32, 3 salida
static ID3D12DescriptorHeap		*s_rtvHeap = NULL;
static UINT						s_heapStep = 0;
static ID3D12RootSignature		*s_rootCS = NULL, *s_rootBlit = NULL;
static ID3D12PipelineState		*s_psoCS = NULL, *s_psoBlit = NULL;
static ID3DBlob					*s_vsBlob = NULL, *s_psBlob = NULL;
static ID3D12Resource			*s_atmBuf = NULL;			// constantes de la atmosfera (cbuffer A del dibujo final)
static float					*s_atmMap = NULL;
static DXGI_FORMAT				s_blitFormat = DXGI_FORMAT_UNKNOWN;
static NVSDK_NGX_Parameter		*s_params = NULL;

// Lo que depende del tamano
static unsigned int				s_w = 0, s_h = 0;
static DXGI_FORMAT				s_colorFormat = DXGI_FORMAT_UNKNOWN, s_depthFormat = DXGI_FORMAT_UNKNOWN;
static ID3D12Resource			*s_colorIn = NULL, *s_depthCopy = NULL, *s_depthR32 = NULL, *s_mv = NULL, *s_out = NULL;
static NVSDK_NGX_Handle			*s_feature = NULL;
static bool						s_ready = false;

// Estado por cuadro
static bool						s_frameJittered = false;
static float					s_jx = 0.0f, s_jy = 0.0f;
static float					s_ndcX = 0.0f, s_ndcY = 0.0f;	// corrimiento del cuadro, para los otros contextos del mundo (agua)
static unsigned int				s_jitterIndex = 0;
static double					s_vpCur[16], s_vpPrev[16];
static bool						s_havePrev = false;
static unsigned int				s_lastEndPresent = 0xFFFFFFFF, s_lastEvalPresent = 0;		// s_presentCount esta arriba, con la atmosfera
static unsigned int				s_evalCount = 0, s_repeatCount = 0;
static double					s_msSum = 0.0;
static unsigned int				s_msN = 0;
static int						s_msAvg100 = 0;

static const char *SHADER_CS =
	"Texture2D<float> gDepth : register(t0);\n"
	"RWTexture2D<float2> gMV : register(u0);\n"
	"RWTexture2D<float> gDepthOut : register(u1);\n"
	"cbuffer C : register(b0) { float4 r0; float4 r1; float4 r2; float4 r3; float2 gSize; float2 gInvSize; float2 gMvScale; float2 gPad; };\n"
	"[numthreads(8, 8, 1)]\n"
	"void main(uint3 id : SV_DispatchThreadID)\n"
	"{\n"
	"	float d = gDepth.Load(int3(id.xy, 0));\n"
	"	float2 uv = (float2(id.xy) + 0.5) * gInvSize;\n"
	"	float2 ndc = float2(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0);\n"
	"	float4 p = ndc.x * r0 + ndc.y * r1 + d * r2 + r3;\n"
	"	float2 mv = float2(0.0, 0.0);\n"
	"	if(p.w > 1e-6)\n"
	"		mv = (p.xy / p.w - ndc) * float2(0.5, -0.5) * gSize * gMvScale;\n"
	"	gMV[id.xy] = mv;\n"
	"	gDepthOut[id.xy] = d;\n"
	"}\n";

static const char *SHADER_VS =
	"float4 main(uint id : SV_VertexID) : SV_Position\n"
	"{\n"
	"	float2 p = float2((id << 1) & 2, id & 2);\n"
	"	return float4(p * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);\n"
	"}\n";

// Dibujo final: copia la imagen de DLAA y, encima, la atmosfera (5 dic 2026).
// b0: inverso de vista x proyeccion (r0 a r3), e0 = (hay atmosfera, depura, 0, 0), sz = ancho, alto y sus inversos.
// b1 (cbuffer A): lo arma AtmLlena en cada cuadro; el orden de aqui y el de alla tienen que coincidir.
static const char *SHADER_PS =
	"Texture2D<float4> gTex : register(t0);\n"
	"Texture2D<float> gDepth : register(t1);\n"
	"cbuffer C : register(b0) { float4 r0; float4 r1; float4 r2; float4 r3; float4 e0; float4 e1; float4 e2; float4 sz; };\n"
	"cbuffer A : register(b1) { float4 aAstro; float4 aAstroCol; float4 aAstroUV; float4 aNiebla; float4 aNiebla2; float4 aVarios; float4 aLuzPos[12]; float4 aLuzCol[12]; float4 aHazA[4]; float4 aHazB[4]; float4 aHazC[4]; };\n"
	"float4 main(float4 pos : SV_Position) : SV_Target\n"
	"{\n"
	"	float3 c = gTex.Load(int3(pos.xy, 0)).rgb;\n"
	"	if(e0.x <= 0.0)\n"
	"		return float4(c, 1.0);\n"
	"	float2 uv = pos.xy * sz.zw;\n"
	"	float2 ndc = float2(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0);\n"
	"	float d = gDepth.Load(int3(pos.xy, 0));\n"
	"	float4 a = ndc.x * r0 + ndc.y * r1 + r3;\n"
	"	float4 b = ndc.x * r0 + ndc.y * r1 + d * r2 + r3;\n"
	"	if(a.w <= 1e-6 || b.w <= 1e-6)\n"
	"		return float4(c, 1.0);\n"
	"	float3 o = a.xyz / a.w;\n"
	"	float3 dv = b.xyz / b.w - o;\n"
	"	float T = length(dv);\n"
	"	float3 dir = dv / max(T, 1e-4);\n"
	"	bool cielo = d >= aAstroUV.z;\n"
	"	float jit = frac(52.9829189 * frac(dot(pos.xy, float2(0.06711056, 0.00583715))));\n"
	"	float3 suma = float3(0.0, 0.0, 0.0);\n"
	"	if(e0.y > 0.0)\n"
	"		c = float3(0.0, 0.0, 0.0);\n"
	"	// Neblina: mas densa a la altura de la camara, se adelgaza hacia arriba\n"
	"	if(aNiebla2.x > 0.0)\n"
	"	{\n"
	"		float fy = clamp(aNiebla2.y * dir.y * T, -1.0, 30.0);\n"
	"		float hf = abs(fy) < 1e-3 ? 1.0 : (1.0 - exp(-fy)) / fy;\n"
	"		float fa = 1.0 - exp(-aNiebla.w * T * hf);\n"
	"		if(cielo)\n"
	"			fa = pow(1.0 - saturate(dir.y), 6.0);\n"
	"		c = lerp(c, aNiebla.rgb, fa * aNiebla2.x);\n"
	"	}\n"
	"	// Brillo de las luces de punto en la neblina (luz 1/d2 integrada a lo largo del rayo, hasta lo que tapa)\n"
	"	if(aNiebla2.z > 0.0)\n"
	"	{\n"
	"		int n = (int) aNiebla2.w;\n"
	"		[loop] for(int i = 0; i < n; ++i)\n"
	"		{\n"
	"			float3 L = aLuzPos[i].xyz - o;\n"
	"			float R = 1.0 / max(aLuzPos[i].w, 1e-5);\n"
	"			float R2 = R * R;\n"
	"			float tc = dot(L, dir);\n"
	"			float h2 = max(dot(L, L) - tc * tc, 0.0);\n"
	"			if(h2 < R2)\n"
	"			{\n"
	"				float s = sqrt(R2 - h2);\n"
	"				float t0 = max(tc - s, 0.0);\n"
	"				float t1 = min(tc + s, T);\n"
	"				if(t1 > t0)\n"
	"				{\n"
	"					float hh = sqrt(h2 + R2 * 0.0036);\n"
	"					float I = (atan((t1 - tc) / hh) - atan((t0 - tc) / hh)) / hh;\n"
	"					float w = 1.0 - h2 / R2;\n"
	"					suma += aLuzCol[i].rgb * (I * R * w * w * aNiebla2.z);\n"
	"				}\n"
	"			}\n"
	"		}\n"
	"	}\n"
	"	// Haces de luz (templos): troncos de cono con neblina dentro\n"
	"	[loop] for(int j = 0; j < 4; ++j)\n"
	"	{\n"
	"		if(aHazC[j].w > 0.0)\n"
	"		{\n"
	"			float3 A = aHazA[j].xyz;\n"
	"			float3 ax = aHazB[j].xyz - A;\n"
	"			float len = max(length(ax), 1e-3);\n"
	"			ax /= len;\n"
	"			float Rb = len * 0.5 + max(aHazA[j].w, aHazB[j].w);\n"
	"			float3 M = A + ax * (len * 0.5) - o;\n"
	"			float tc = dot(M, dir);\n"
	"			float h2 = dot(M, M) - tc * tc;\n"
	"			if(h2 < Rb * Rb)\n"
	"			{\n"
	"				float s = sqrt(Rb * Rb - h2);\n"
	"				float t0 = max(tc - s, 0.0);\n"
	"				float t1 = min(tc + s, T);\n"
	"				if(t1 > t0)\n"
	"				{\n"
	"					float borde = min(len * 0.35, 50.0);\n"
	"					float acc = 0.0;\n"
	"					[loop] for(int k = 0; k < 20; ++k)\n"
	"					{\n"
	"						float3 p = o + dir * lerp(t0, t1, (k + jit) / 20.0) - A;\n"
	"						float u = dot(p, ax);\n"
	"						float rr = length(p - ax * u);\n"
	"						float rad = max(lerp(aHazA[j].w, aHazB[j].w, saturate(u / len)), 1e-3);\n"
	"						float f = saturate(1.0 - rr / rad);\n"
	"						acc += f * f * smoothstep(0.0, borde, u) * (1.0 - smoothstep(len - borde, len, u));\n"
	"					}\n"
	"					suma += aHazC[j].rgb * (acc * (t1 - t0) / 20.0 * aHazC[j].w);\n"
	"				}\n"
	"			}\n"
	"		}\n"
	"	}\n"
	"	// Rayos del sol o de la luna: del pixel hacia el astro en pantalla; solo cuenta lo que es cielo\n"
	"	if(aAstro.w > 0.0)\n"
	"	{\n"
	"		float fase = pow(saturate(dot(dir, aAstro.xyz)), aAstroCol.w);\n"
	"		if(fase > 0.002)\n"
	"		{\n"
	"			float2 paso = aAstroUV.xy - uv;\n"
	"			float acc = 0.0, wsum = 0.0, w = 1.0;\n"
	"			[loop] for(int i = 0; i < 32; ++i)\n"
	"			{\n"
	"				float2 p = uv + paso * ((i + jit) / 32.0);\n"
	"				if(p.x > 0.0 && p.y > 0.0 && p.x < 1.0 && p.y < 1.0)\n"
	"				{\n"
	"					acc += gDepth.Load(int3(p * sz.xy, 0)) >= aAstroUV.z ? w : 0.0;\n"
	"					wsum += w;\n"
	"				}\n"
	"				w *= 0.96;\n"
	"			}\n"
	"			float aire = cielo ? 1.0 : saturate(T * aVarios.x);\n"
	"			suma += aAstroCol.rgb * (aAstro.w * fase * aire * acc / max(wsum, 1e-3));\n"
	"		}\n"
	"	}\n"
	"	return float4(c + suma, 1.0);\n"
	"}\n";

typedef HRESULT (WINAPI *RomD3DCompileFn)(LPCVOID, SIZE_T, LPCSTR, const D3D_SHADER_MACRO *, ID3DInclude *, LPCSTR, LPCSTR, UINT, UINT, ID3DBlob **, ID3DBlob **);
typedef HRESULT (WINAPI *RomSerializeRootFn)(const D3D12_ROOT_SIGNATURE_DESC *, D3D_ROOT_SIGNATURE_VERSION, ID3DBlob **, ID3DBlob **);

#define ROM_RELEASE(x) do { if(x) { (x)->Release(); (x) = NULL; } } while(0)

// ---- Matrices 4x4 por filas, en doble precision ----
static void MatMul(const double *a, const double *b, double *o)
{
	for(int i = 0; i < 4; ++i)
		for(int j = 0; j < 4; ++j)
			o[i * 4 + j] = a[i * 4 + 0] * b[0 * 4 + j] + a[i * 4 + 1] * b[1 * 4 + j] + a[i * 4 + 2] * b[2 * 4 + j] + a[i * 4 + 3] * b[3 * 4 + j];
}

static bool MatInv(const double *m, double *inv)
{
	inv[0] = m[5] * m[10] * m[15] - m[5] * m[11] * m[14] - m[9] * m[6] * m[15] + m[9] * m[7] * m[14] + m[13] * m[6] * m[11] - m[13] * m[7] * m[10];
	inv[4] = -m[4] * m[10] * m[15] + m[4] * m[11] * m[14] + m[8] * m[6] * m[15] - m[8] * m[7] * m[14] - m[12] * m[6] * m[11] + m[12] * m[7] * m[10];
	inv[8] = m[4] * m[9] * m[15] - m[4] * m[11] * m[13] - m[8] * m[5] * m[15] + m[8] * m[7] * m[13] + m[12] * m[5] * m[11] - m[12] * m[7] * m[9];
	inv[12] = -m[4] * m[9] * m[14] + m[4] * m[10] * m[13] + m[8] * m[5] * m[14] - m[8] * m[6] * m[13] - m[12] * m[5] * m[10] + m[12] * m[6] * m[9];
	inv[1] = -m[1] * m[10] * m[15] + m[1] * m[11] * m[14] + m[9] * m[2] * m[15] - m[9] * m[3] * m[14] - m[13] * m[2] * m[11] + m[13] * m[3] * m[10];
	inv[5] = m[0] * m[10] * m[15] - m[0] * m[11] * m[14] - m[8] * m[2] * m[15] + m[8] * m[3] * m[14] + m[12] * m[2] * m[11] - m[12] * m[3] * m[10];
	inv[9] = -m[0] * m[9] * m[15] + m[0] * m[11] * m[13] + m[8] * m[1] * m[15] - m[8] * m[3] * m[13] - m[12] * m[1] * m[11] + m[12] * m[3] * m[9];
	inv[13] = m[0] * m[9] * m[14] - m[0] * m[10] * m[13] - m[8] * m[1] * m[14] + m[8] * m[2] * m[13] + m[12] * m[1] * m[10] - m[12] * m[2] * m[9];
	inv[2] = m[1] * m[6] * m[15] - m[1] * m[7] * m[14] - m[5] * m[2] * m[15] + m[5] * m[3] * m[14] + m[13] * m[2] * m[7] - m[13] * m[3] * m[6];
	inv[6] = -m[0] * m[6] * m[15] + m[0] * m[7] * m[14] + m[4] * m[2] * m[15] - m[4] * m[3] * m[14] - m[12] * m[2] * m[7] + m[12] * m[3] * m[6];
	inv[10] = m[0] * m[5] * m[15] - m[0] * m[7] * m[13] - m[4] * m[1] * m[15] + m[4] * m[3] * m[13] + m[12] * m[1] * m[7] - m[12] * m[3] * m[5];
	inv[14] = -m[0] * m[5] * m[14] + m[0] * m[6] * m[13] + m[4] * m[1] * m[14] - m[4] * m[2] * m[13] - m[12] * m[1] * m[6] + m[12] * m[2] * m[5];
	inv[3] = -m[1] * m[6] * m[11] + m[1] * m[7] * m[10] + m[5] * m[2] * m[11] - m[5] * m[3] * m[10] - m[9] * m[2] * m[7] + m[9] * m[3] * m[6];
	inv[7] = m[0] * m[6] * m[11] - m[0] * m[7] * m[10] - m[4] * m[2] * m[11] + m[4] * m[3] * m[10] + m[8] * m[2] * m[7] - m[8] * m[3] * m[6];
	inv[11] = -m[0] * m[5] * m[11] + m[0] * m[7] * m[9] + m[4] * m[1] * m[11] - m[4] * m[3] * m[9] - m[8] * m[1] * m[7] + m[8] * m[3] * m[5];
	inv[15] = m[0] * m[5] * m[10] - m[0] * m[6] * m[9] - m[4] * m[1] * m[10] + m[4] * m[2] * m[9] + m[8] * m[1] * m[6] - m[8] * m[2] * m[5];

	double det = m[0] * inv[0] + m[1] * inv[4] + m[2] * inv[8] + m[3] * inv[12];
	if(det == 0.0)
		return false;
	det = 1.0 / det;
	for(int i = 0; i < 16; ++i)
		inv[i] *= det;
	return true;
}

static float Halton(unsigned int i, unsigned int base)
{
	float f = 1.0f, r = 0.0f;
	while(i > 0)
	{
		f /= (float) base;
		r += f * (float) (i % base);
		i /= base;
	}
	return r;
}

static void WaitGpu()
{
	if(s_fence == NULL || s_event == NULL)
		return;
	if(s_fence->GetCompletedValue() < s_fenceValue)
	{
		if(SUCCEEDED(s_fence->SetEventOnCompletion(s_fenceValue, s_event)))
			WaitForSingleObject(s_event, 5000);
	}
}

static void Tr(ID3D12Resource *r, D3D12_RESOURCE_STATES antes, D3D12_RESOURCE_STATES despues)
{
	D3D12_RESOURCE_BARRIER b;
	memset(&b, 0, sizeof(b));
	b.Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION;
	b.Transition.pResource = r;
	b.Transition.Subresource = D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES;
	b.Transition.StateBefore = antes;
	b.Transition.StateAfter = despues;
	s_list->ResourceBarrier(1, &b);
}

static bool Compile(RomD3DCompileFn compilar, const char *fuente, const char *perfil, ID3DBlob **salida)
{
	ID3DBlob *errores = NULL;
	HRESULT hr = compilar(fuente, strlen(fuente), NULL, NULL, NULL, "main", perfil, 0, 0, salida, &errores);
	if(FAILED(hr))
	{
		Log("DLAA: no compilo el sombreador %s (0x%08X): %s", perfil, (unsigned int) hr, errores ? (const char *) errores->GetBufferPointer() : "");
		ROM_RELEASE(errores);
		return false;
	}
	ROM_RELEASE(errores);
	return true;
}

static bool CreateRoot(RomSerializeRootFn serializar, const D3D12_ROOT_SIGNATURE_DESC *desc, ID3D12RootSignature **salida)
{
	ID3DBlob *blob = NULL, *errores = NULL;
	HRESULT hr = serializar(desc, D3D_ROOT_SIGNATURE_VERSION_1, &blob, &errores);
	if(SUCCEEDED(hr))
		hr = s_dev12->CreateRootSignature(0, blob->GetBufferPointer(), blob->GetBufferSize(), IID_PPV_ARGS(salida));
	ROM_RELEASE(blob);
	ROM_RELEASE(errores);
	return SUCCEEDED(hr);
}

// Lista de ordenes, sombreadores y tablas: una sola vez.
static bool CreatePipeline()
{
	if(s_pipelineTried)
		return s_pipelineOk;
	s_pipelineTried = true;

	HMODULE compilador = LoadLibraryA("d3dcompiler_47.dll");
	HMODULE d3d12 = GetModuleHandleA("d3d12.dll");
	RomD3DCompileFn compilar = compilador ? (RomD3DCompileFn) GetProcAddress(compilador, "D3DCompile") : NULL;
	RomSerializeRootFn serializar = d3d12 ? (RomSerializeRootFn) GetProcAddress(d3d12, "D3D12SerializeRootSignature") : NULL;
	if(compilar == NULL || serializar == NULL)
	{
		Log("DLAA: falta d3dcompiler_47.dll o d3d12.dll.");
		return false;
	}

	if(FAILED(s_dev12->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, IID_PPV_ARGS(&s_alloc))) ||
	   FAILED(s_dev12->CreateCommandList(0, D3D12_COMMAND_LIST_TYPE_DIRECT, s_alloc, NULL, IID_PPV_ARGS(&s_list))) ||
	   FAILED(s_dev12->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&s_fence))))
	{
		Log("DLAA: no se pudo crear la lista de ordenes.");
		return false;
	}
	s_list->Close();
	s_event = CreateEventA(NULL, FALSE, FALSE, NULL);

	D3D12_DESCRIPTOR_HEAP_DESC hd;
	memset(&hd, 0, sizeof(hd));
	hd.Type = D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV;
	hd.NumDescriptors = 5;
	hd.Flags = D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE;
	if(FAILED(s_dev12->CreateDescriptorHeap(&hd, IID_PPV_ARGS(&s_heap))))
		return false;
	hd.Type = D3D12_DESCRIPTOR_HEAP_TYPE_RTV;
	hd.NumDescriptors = 1;
	hd.Flags = D3D12_DESCRIPTOR_HEAP_FLAG_NONE;
	if(FAILED(s_dev12->CreateDescriptorHeap(&hd, IID_PPV_ARGS(&s_rtvHeap))))
		return false;
	s_heapStep = s_dev12->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV);

	// Tabla del calculo de vectores: 24 numeros + (profundidad, vectores, profundidad R32)
	D3D12_DESCRIPTOR_RANGE rangos[2];
	memset(rangos, 0, sizeof(rangos));
	rangos[0].RangeType = D3D12_DESCRIPTOR_RANGE_TYPE_SRV;
	rangos[0].NumDescriptors = 1;
	rangos[0].BaseShaderRegister = 0;
	rangos[0].OffsetInDescriptorsFromTableStart = 0;
	rangos[1].RangeType = D3D12_DESCRIPTOR_RANGE_TYPE_UAV;
	rangos[1].NumDescriptors = 2;
	rangos[1].BaseShaderRegister = 0;
	rangos[1].OffsetInDescriptorsFromTableStart = 1;

	D3D12_ROOT_PARAMETER pars[2];
	memset(pars, 0, sizeof(pars));
	pars[0].ParameterType = D3D12_ROOT_PARAMETER_TYPE_32BIT_CONSTANTS;
	pars[0].Constants.ShaderRegister = 0;
	pars[0].Constants.Num32BitValues = 24;
	pars[0].ShaderVisibility = D3D12_SHADER_VISIBILITY_ALL;
	pars[1].ParameterType = D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE;
	pars[1].DescriptorTable.NumDescriptorRanges = 2;
	pars[1].DescriptorTable.pDescriptorRanges = rangos;
	pars[1].ShaderVisibility = D3D12_SHADER_VISIBILITY_ALL;

	D3D12_ROOT_SIGNATURE_DESC rd;
	memset(&rd, 0, sizeof(rd));
	rd.NumParameters = 2;
	rd.pParameters = pars;
	if(!CreateRoot(serializar, &rd, &s_rootCS))
	{
		Log("DLAA: no se pudo crear la tabla del calculo de vectores.");
		return false;
	}

	// Tabla del dibujo final: una textura
	D3D12_DESCRIPTOR_RANGE rangoBlit;
	memset(&rangoBlit, 0, sizeof(rangoBlit));
	rangoBlit.RangeType = D3D12_DESCRIPTOR_RANGE_TYPE_SRV;
	rangoBlit.NumDescriptors = 2;		// color final y profundidad (para el haz de luz)
	D3D12_ROOT_PARAMETER parBlit[3];
	memset(parBlit, 0, sizeof(parBlit));
	parBlit[2].ParameterType = D3D12_ROOT_PARAMETER_TYPE_CBV;		// atmosfera: cbuffer A en b1
	parBlit[2].Descriptor.ShaderRegister = 1;
	parBlit[2].ShaderVisibility = D3D12_SHADER_VISIBILITY_PIXEL;
	parBlit[0].ParameterType = D3D12_ROOT_PARAMETER_TYPE_32BIT_CONSTANTS;
	parBlit[0].Constants.ShaderRegister = 0;
	parBlit[0].Constants.Num32BitValues = 32;
	parBlit[0].ShaderVisibility = D3D12_SHADER_VISIBILITY_PIXEL;
	parBlit[1].ParameterType = D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE;
	parBlit[1].DescriptorTable.NumDescriptorRanges = 1;
	parBlit[1].DescriptorTable.pDescriptorRanges = &rangoBlit;
	parBlit[1].ShaderVisibility = D3D12_SHADER_VISIBILITY_PIXEL;
	memset(&rd, 0, sizeof(rd));
	rd.NumParameters = 3;
	rd.pParameters = parBlit;
	if(!CreateRoot(serializar, &rd, &s_rootBlit))
	{
		Log("DLAA: no se pudo crear la tabla del dibujo final.");
		return false;
	}

	// Constantes de la atmosfera: un bufer chico que se reescribe en cada cuadro (la tarjeta ya termino el anterior)
	{
		D3D12_HEAP_PROPERTIES hp;
		memset(&hp, 0, sizeof(hp));
		hp.Type = D3D12_HEAP_TYPE_UPLOAD;
		D3D12_RESOURCE_DESC bd;
		memset(&bd, 0, sizeof(bd));
		bd.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
		bd.Width = 1024;		// ROM_ATM_FLOATS * 4 = 672 bytes, redondeado
		bd.Height = 1;
		bd.DepthOrArraySize = 1;
		bd.MipLevels = 1;
		bd.SampleDesc.Count = 1;
		bd.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
		void *mapa = NULL;
		if(FAILED(s_dev12->CreateCommittedResource(&hp, D3D12_HEAP_FLAG_NONE, &bd, D3D12_RESOURCE_STATE_GENERIC_READ, NULL, IID_PPV_ARGS(&s_atmBuf))) ||
		   FAILED(s_atmBuf->Map(0, NULL, &mapa)) || mapa == NULL)
		{
			Log("DLAA: no se pudo crear el bufer de la atmosfera.");
			return false;
		}
		s_atmMap = (float *) mapa;
		memset(s_atmMap, 0, 1024);
	}

	ID3DBlob *cs = NULL;
	if(!Compile(compilar, SHADER_CS, "cs_5_0", &cs) || !Compile(compilar, SHADER_VS, "vs_5_0", &s_vsBlob) || !Compile(compilar, SHADER_PS, "ps_5_0", &s_psBlob))
	{
		ROM_RELEASE(cs);
		return false;
	}

	D3D12_COMPUTE_PIPELINE_STATE_DESC cd;
	memset(&cd, 0, sizeof(cd));
	cd.pRootSignature = s_rootCS;
	cd.CS.pShaderBytecode = cs->GetBufferPointer();
	cd.CS.BytecodeLength = cs->GetBufferSize();
	HRESULT hr = s_dev12->CreateComputePipelineState(&cd, IID_PPV_ARGS(&s_psoCS));
	ROM_RELEASE(cs);
	if(FAILED(hr))
	{
		Log("DLAA: no se pudo crear el calculo de vectores (0x%08X).", (unsigned int) hr);
		return false;
	}

	NVSDK_NGX_Result r = NVSDK_NGX_D3D12_AllocateParameters(&s_params);
	if(NVSDK_NGX_FAILED(r) || s_params == NULL)
	{
		Log("DLAA: NGX no dio parametros (0x%08X).", (unsigned int) r);
		return false;
	}

	s_pipelineOk = true;
	return true;
}

static bool CreateBlitPso(DXGI_FORMAT formato)
{
	if(s_psoBlit && s_blitFormat == formato)
		return true;
	ROM_RELEASE(s_psoBlit);

	D3D12_GRAPHICS_PIPELINE_STATE_DESC gd;
	memset(&gd, 0, sizeof(gd));
	gd.pRootSignature = s_rootBlit;
	gd.VS.pShaderBytecode = s_vsBlob->GetBufferPointer();
	gd.VS.BytecodeLength = s_vsBlob->GetBufferSize();
	gd.PS.pShaderBytecode = s_psBlob->GetBufferPointer();
	gd.PS.BytecodeLength = s_psBlob->GetBufferSize();
	gd.BlendState.RenderTarget[0].RenderTargetWriteMask = D3D12_COLOR_WRITE_ENABLE_ALL;
	gd.SampleMask = 0xFFFFFFFF;
	gd.RasterizerState.FillMode = D3D12_FILL_MODE_SOLID;
	gd.RasterizerState.CullMode = D3D12_CULL_MODE_NONE;
	gd.RasterizerState.DepthClipEnable = TRUE;
	gd.PrimitiveTopologyType = D3D12_PRIMITIVE_TOPOLOGY_TYPE_TRIANGLE;
	gd.NumRenderTargets = 1;
	gd.RTVFormats[0] = formato;
	gd.SampleDesc.Count = 1;
	HRESULT hr = s_dev12->CreateGraphicsPipelineState(&gd, IID_PPV_ARGS(&s_psoBlit));
	if(FAILED(hr))
	{
		Log("DLAA: no se pudo crear el dibujo final para el formato %d (0x%08X).", (int) formato, (unsigned int) hr);
		return false;
	}
	s_blitFormat = formato;
	return true;
}

static void ReleaseSized()
{
	WaitGpu();
	if(s_feature)
	{
		NVSDK_NGX_D3D12_ReleaseFeature(s_feature);
		s_feature = NULL;
	}
	ROM_RELEASE(s_colorIn);
	ROM_RELEASE(s_depthCopy);
	ROM_RELEASE(s_depthR32);
	ROM_RELEASE(s_mv);
	ROM_RELEASE(s_out);
	s_ready = false;
	s_w = s_h = 0;
	s_havePrev = false;
}

static bool CreateTex(DXGI_FORMAT formato, D3D12_RESOURCE_FLAGS banderas, D3D12_RESOURCE_STATES estado, ID3D12Resource **salida)
{
	D3D12_HEAP_PROPERTIES hp;
	memset(&hp, 0, sizeof(hp));
	hp.Type = D3D12_HEAP_TYPE_DEFAULT;
	D3D12_RESOURCE_DESC d;
	memset(&d, 0, sizeof(d));
	d.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
	d.Width = s_w;
	d.Height = s_h;
	d.DepthOrArraySize = 1;
	d.MipLevels = 1;
	d.Format = formato;
	d.SampleDesc.Count = 1;
	d.Flags = banderas;
	return SUCCEEDED(s_dev12->CreateCommittedResource(&hp, D3D12_HEAP_FLAG_NONE, &d, estado, NULL, IID_PPV_ARGS(salida)));
}

// Texturas propias y funcion DLAA para un tamano y unos formatos.
static bool CreateSized(unsigned int w, unsigned int h, DXGI_FORMAT color, DXGI_FORMAT profundidad)
{
	ReleaseSized();

	DXGI_FORMAT sinTipo, lectura;
	switch(profundidad)
	{
	case DXGI_FORMAT_R24G8_TYPELESS:		// Runes Of Mods S7: la profundidad legible (INTZ) llega sin tipo
	case DXGI_FORMAT_D24_UNORM_S8_UINT:	sinTipo = DXGI_FORMAT_R24G8_TYPELESS;	lectura = DXGI_FORMAT_R24_UNORM_X8_TYPELESS;	break;
	case DXGI_FORMAT_D32_FLOAT:			sinTipo = DXGI_FORMAT_R32_TYPELESS;		lectura = DXGI_FORMAT_R32_FLOAT;				break;
	case DXGI_FORMAT_D16_UNORM:			sinTipo = DXGI_FORMAT_R16_TYPELESS;		lectura = DXGI_FORMAT_R16_UNORM;				break;
	default:
		Log("DLAA: formato de profundidad %d sin soporte.", (int) profundidad);
		return false;
	}

	s_w = w;
	s_h = h;
	s_colorFormat = color;
	s_depthFormat = profundidad;

	if(!CreateBlitPso(color))
		return false;

	if(!CreateTex(color, D3D12_RESOURCE_FLAG_NONE, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, &s_colorIn) ||
	   !CreateTex(sinTipo, D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, &s_depthCopy) ||
	   !CreateTex(DXGI_FORMAT_R32_FLOAT, D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS, D3D12_RESOURCE_STATE_UNORDERED_ACCESS, &s_depthR32) ||
	   !CreateTex(DXGI_FORMAT_R16G16_FLOAT, D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS, D3D12_RESOURCE_STATE_UNORDERED_ACCESS, &s_mv) ||
	   !CreateTex(DXGI_FORMAT_R8G8B8A8_UNORM, D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS, D3D12_RESOURCE_STATE_UNORDERED_ACCESS, &s_out))
	{
		Log("DLAA: no se pudieron crear las texturas de %u x %u.", w, h);
		return false;
	}

	D3D12_CPU_DESCRIPTOR_HANDLE hnd = s_heap->GetCPUDescriptorHandleForHeapStart();
	D3D12_SHADER_RESOURCE_VIEW_DESC sd;
	memset(&sd, 0, sizeof(sd));
	sd.Format = lectura;
	sd.ViewDimension = D3D12_SRV_DIMENSION_TEXTURE2D;
	sd.Shader4ComponentMapping = D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING;
	sd.Texture2D.MipLevels = 1;
	s_dev12->CreateShaderResourceView(s_depthCopy, &sd, hnd);

	D3D12_UNORDERED_ACCESS_VIEW_DESC ud;
	memset(&ud, 0, sizeof(ud));
	ud.ViewDimension = D3D12_UAV_DIMENSION_TEXTURE2D;
	ud.Format = DXGI_FORMAT_R16G16_FLOAT;
	hnd.ptr += s_heapStep;
	s_dev12->CreateUnorderedAccessView(s_mv, NULL, &ud, hnd);
	ud.Format = DXGI_FORMAT_R32_FLOAT;
	hnd.ptr += s_heapStep;
	s_dev12->CreateUnorderedAccessView(s_depthR32, NULL, &ud, hnd);

	sd.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
	hnd.ptr += s_heapStep;
	s_dev12->CreateShaderResourceView(s_out, &sd, hnd);
	sd.Format = DXGI_FORMAT_R32_FLOAT;
	hnd.ptr += s_heapStep;
	s_dev12->CreateShaderResourceView(s_depthR32, &sd, hnd);

	// La funcion DLAA
	NVSDK_NGX_DLSS_Create_Params crear;
	memset(&crear, 0, sizeof(crear));
	crear.Feature.InWidth = w;
	crear.Feature.InHeight = h;
	crear.Feature.InTargetWidth = w;
	crear.Feature.InTargetHeight = h;
	crear.Feature.InPerfQualityValue = NVSDK_NGX_PerfQuality_Value_DLAA;
	// Color sin alto rango, profundidad normal (0 cerca), vectores al tamano de dibujo y sin vibrar.
	crear.InFeatureCreateFlags = NVSDK_NGX_DLSS_Feature_Flags_MVLowRes | (s_autoExposure ? NVSDK_NGX_DLSS_Feature_Flags_AutoExposure : 0);

	if(s_preset > 0)
		NVSDK_NGX_Parameter_SetUI(s_params, NVSDK_NGX_Parameter_DLSS_Hint_Render_Preset_DLAA, (unsigned int) s_preset);

	s_alloc->Reset();
	s_list->Reset(s_alloc, NULL);
	NVSDK_NGX_Result r = NGX_D3D12_CREATE_DLSS_EXT(s_list, 1, 1, &s_feature, s_params, &crear);
	s_list->Close();
	ID3D12CommandList *listas[1] = { s_list };
	s_queue->ExecuteCommandLists(1, listas);
	s_queue->Signal(s_fence, ++s_fenceValue);
	WaitGpu();

	if(NVSDK_NGX_FAILED(r) || s_feature == NULL)
	{
		Log("DLAA: NO se pudo crear la funcion a %u x %u (0x%08X).", w, h, (unsigned int) r);
		s_feature = NULL;
		return false;
	}

	Log("DLAA: funcion creada a %u x %u (color DXGI %d, profundidad DXGI %d, exposicion automatica %d, modelo %d).", w, h, (int) color, (int) profundidad, s_autoExposure, s_preset);
	s_ready = true;
	return true;
}

// Claves de la atmosfera en client.config.ini, seccion [runes of mods], con valor por omision.
static int AtmClave(const char *clave, int porOmision)
{
	char ruta[MAX_PATH];
	if(!RomGfx_IniPath(ruta))
		return porOmision;
	return (int) GetPrivateProfileIntA("runes of mods", clave, porOmision, ruta);
}

static int AtmRango(int v, int minimo, int maximo)
{
	return v < minimo ? minimo : (v > maximo ? maximo : v);
}

// Cambia un ajuste de la atmosfera y lo guarda solo si de verdad cambio (el panel puede llamar seguido).
static void AtmPon(int *donde, const char *clave, int valor)
{
	if(*donde == valor)
		return;
	*donde = valor;
	RomGfx_SetStartupKey(clave, valor);
}

void RomDLSS_SetDevice(IUnknown *d3d9Device)
{
	s_devUnknown = d3d9Device;
}

int RomDLSS_Wanted()
{
	if(s_want < 0)
	{
		s_want = RomDLSS_Asked();
		s_autoExposure = RomGfx_StartupKey("dlaa auto exposure") ? 1 : 0;
		s_preset = RomGfx_StartupKey("dlaa preset");
		if(s_preset < 0 || s_preset > 15)
			s_preset = 0;
		s_atmOn = AtmClave("atm", 1) ? 1 : 0;
		s_atmRayos = AtmRango(AtmClave("atm rayos", 100), 0, 400);
		s_atmNiebla = AtmRango(AtmClave("atm niebla", 100), 0, 400);
		s_atmBrillo = AtmRango(AtmClave("atm brillo", 100), 0, 400);
		s_atmHaces = AtmRango(AtmClave("atm haces", 100), 0, 400);
		s_atmCielo = AtmRango(AtmClave("atm cielo", 1), 1, 5000);
	}
	return (s_want && s_dx12Active && !s_failed) ? 1 : 0;
}

int RomDLSS_BeginWorld(const float *view16, const float *proj16, float *ndcX, float *ndcY)
{
	s_frameJittered = false;
	if(!RomDLSS_Wanted() || !s_ready || s_w == 0 || s_h == 0 || view16 == NULL || proj16 == NULL)
		return 0;

	double v[16], p[16];
	for(int i = 0; i < 16; ++i)
	{
		v[i] = view16[i];
		p[i] = proj16[i];
	}
	MatMul(v, p, s_vpCur);

	if(s_fixed != 0)
	{
		s_jx = (float) s_fixed;
		s_jy = (float) s_fixed * 0.5f;
	}
	else if(s_const != 0)
	{
		s_jx = s_jy = (float) s_const * 0.25f;
	}
	else if(s_signJx == 0 && s_signJy == 0)
	{
		s_jx = s_jy = 0.0f;
	}
	else
	{
		s_jitterIndex = (s_jitterIndex + 1) % 8;
		s_jx = Halton(s_jitterIndex + 1, 2) - 0.5f;
		s_jy = Halton(s_jitterIndex + 1, 3) - 0.5f;
	}

	// La imagen se corre (jx, jy) pixeles: +x a la derecha, +y hacia abajo.
	*ndcX = 2.0f * s_jx / (float) s_w;
	*ndcY = -2.0f * s_jy / (float) s_h;
	s_ndcX = *ndcX;
	s_ndcY = *ndcY;
	s_frameJittered = true;
	return 1;
}

// El agua y lo que se dibuja despues de ella (pasto, particulas) van en otros contextos: usan la misma vibracion del cuadro.
int RomDLSS_FrameJitter(float *ndcX, float *ndcY)
{
	if(!s_frameJittered)
		return 0;
	*ndcX = s_ndcX;
	*ndcY = s_ndcY;
	return 1;
}

static void Fail(const char *motivo)
{
	Log("DLAA apagado: %s", motivo);
	s_failed = true;
	s_frameJittered = false;
}

// Arma las constantes del dibujo final: kk = cbuffer C (32 numeros), A = cbuffer A (ROM_ATM_FLOATS).
// Orden de A, de 4 en 4: 0 astro (direccion, fuerza) | 1 color del astro, exponente | 2 astro en pantalla (u, v), umbral de cielo |
// 3 color de la neblina, densidad | 4 (tope de neblina, caida con la altura, brillo de luces, cuantas luces) | 5 (1 / distancia de aire lleno) |
// 6-17 luces pos | 18-29 luces color | 30-33 haz arriba + radio | 34-37 haz abajo + radio | 38-41 haz color + intensidad.
static void AtmLlena(float *kk, float *A)
{
	memset(kk, 0, sizeof(float) * 32);
	memset(A, 0, sizeof(float) * ROM_ATM_FLOATS);
	kk[28] = (float) s_w; kk[29] = (float) s_h; kk[30] = 1.0f / (float) s_w; kk[31] = 1.0f / (float) s_h;

	double inv[16];
	if(!s_atmOn || !MatInv(s_vpCur, inv))
		return;
	for(int i = 0; i < 16; ++i)
		kk[i] = (float) inv[i];

	bool hayAmb = AtmVigente(s_ambSello);
	float noche = hayAmb ? s_ambNoche : 0.0f, nublado = hayAmb ? s_ambNublado : 0.0f;
	int perfil = hayAmb ? s_ambPerfil : 0, interior = hayAmb ? s_ambInterior : 0;
	bool algo = false;

	A[10] = 1.0f - (float) s_atmCielo * 1e-6f;		// de esta profundidad en adelante es cielo (el cielo no escribe profundidad: queda en 1)
	A[20] = 1.0f / 600.0f;							// a 600 unidades el aire ya dispersa todo el rayo; lo cercano, casi nada

	// (a) Rayos del sol de dia y de la luna de noche. Solo a cielo abierto y con el astro delante de la camara.
	if(AtmVigente(s_astroSello) && s_astroFuerza > 0.0f && s_atmRayos > 0 && perfil == 0 && interior == 0)
	{
		const double *vp = s_vpCur;
		double dx = s_astro[0], dy = s_astro[1], dz = s_astro[2];
		double cx = dx * vp[0] + dy * vp[4] + dz * vp[8];
		double cy = dx * vp[1] + dy * vp[5] + dz * vp[9];
		double cw = dx * vp[3] + dy * vp[7] + dz * vp[11];
		if(cw > 1e-4)
		{
			float nx = (float) (cx / cw), ny = (float) (cy / cw);
			float m = fabsf(nx) > fabsf(ny) ? fabsf(nx) : fabsf(ny);
			float fuera = 1.0f - (m - 1.0f) / 0.75f;		// se apaga cuando el astro sale de la pantalla
			if(fuera > 1.0f) fuera = 1.0f;
			float f = s_astroFuerza * fuera * (1.0f - 0.85f * nublado) * (float) s_atmRayos / 100.0f * (s_astroLuna ? 0.16f : 0.40f);
			if(f > 0.001f)
			{
				A[0] = s_astro[0]; A[1] = s_astro[1]; A[2] = s_astro[2]; A[3] = f;
				if(s_astroLuna)
				{
					A[4] = 0.55f; A[5] = 0.70f; A[6] = 1.00f; A[7] = 10.0f;
				}
				else
				{
					float t = s_astro[1] / 0.5f;		// sol bajo: naranja; sol alto: casi blanco
					if(t < 0.0f) t = 0.0f;
					if(t > 1.0f) t = 1.0f;
					A[4] = 1.00f; A[5] = 0.55f + 0.35f * t; A[6] = 0.25f + 0.45f * t; A[7] = 6.0f;
				}
				A[8] = nx * 0.5f + 0.5f; A[9] = 0.5f - ny * 0.5f;
				algo = true;
			}
		}
	}

	// (b) y (c) Neblina: azulada de noche a cielo abierto; tenue y calida en templos. En cuevas no (son oscuras a proposito).
	if(s_atmNiebla > 0)
	{
		float nf = (float) s_atmNiebla / 100.0f;
		if(perfil == 2)
		{
			A[12] = 0.17f; A[13] = 0.20f; A[14] = 0.15f; A[15] = 0.0022f;
			A[16] = 0.30f * nf; A[17] = 0.0040f;
		}
		else if(perfil == 0 && interior == 0 && noche > 0.01f)
		{
			A[12] = 0.11f; A[13] = 0.17f; A[14] = 0.30f; A[15] = 0.0010f;
			A[16] = 0.42f * noche * nf; A[17] = 0.0025f;
		}
		if(A[16] > 1.0f) A[16] = 1.0f;
		if(A[16] > 0.0f) algo = true;
	}

	// (b) Brillo alrededor de las luces de punto: de noche, bajo techo y en mazmorras
	if(s_atmBrillo > 0 && AtmVigente(s_luzSello) && s_luzN > 0)
	{
		float cuanto = perfil ? 1.0f : (interior ? (noche > 0.6f ? noche : 0.6f) : noche);
		float g = 0.006f * cuanto * (float) s_atmBrillo / 100.0f;
		if(g > 0.00001f)
		{
			A[18] = g; A[19] = (float) s_luzN;
			memcpy(A + 6 * 4, s_luzPos, sizeof(float) * 4 * s_luzN);
			memcpy(A + 18 * 4, s_luzCol, sizeof(float) * 4 * s_luzN);
			algo = true;
		}
	}

	// (c) Haces de luz
	if(s_atmHaces > 0)
	{
		for(int j = 0; j < ROM_ATM_HACES; ++j)
		{
			const RomAtmHaz &h = s_atmHaz[j];
			if(!AtmVigente(h.sello) || !(h.c[3] > 0.0f))
				continue;
			memcpy(A + (30 + j) * 4, h.a, sizeof(h.a));
			memcpy(A + (34 + j) * 4, h.b, sizeof(h.b));
			memcpy(A + (38 + j) * 4, h.c, sizeof(h.c));
			A[(38 + j) * 4 + 3] = h.c[3] * (float) s_atmHaces / 100.0f;
			algo = true;
		}
	}

	kk[16] = (algo || s_atmDepura) ? 1.0f : 0.0f;
	kk[17] = s_atmDepura ? 1.0f : 0.0f;
}

void RomDLSS_EndWorld()
{
	bool vibrado = s_frameJittered;
	s_frameJittered = false;

	if(!RomDLSS_Wanted() || s_devUnknown == NULL)
		return;

	// El contexto del mundo solo deberia dibujarse una vez por cuadro
	if(s_lastEndPresent == s_presentCount)
	{
		if(++s_repeatCount == 1)
			Log("DLAA: AVISO, el mundo se dibujo dos veces en un cuadro; solo se procesa la primera.");
		return;
	}
	s_lastEndPresent = s_presentCount;

	// Arranque tardio (DLAA encendido desde el panel)
	if(!s_ngxStarted && !s_ngxTried)
		RomDLSS_Startup(s_devUnknown, 0, 0);
	if(!s_dlssAvailable || s_dev9 == NULL || s_dev12 == NULL || s_queue == NULL)
	{
		Fail("DLSS no esta disponible.");
		return;
	}
	if(!CreatePipeline())
	{
		Fail("no se pudo preparar DirectX 12.");
		return;
	}

	LARGE_INTEGER t0, t1, frec;
	QueryPerformanceCounter(&t0);

	IDirect3DSurface9 *rt = NULL, *ds = NULL;
	ID3D12Resource *color = NULL, *prof = NULL;
	bool colorFuera = false, profFuera = false, enviado = false;

	do
	{
		if(FAILED(s_dev9->GetRenderTarget(0, &rt)) || rt == NULL || FAILED(s_dev9->GetDepthStencilSurface(&ds)) || ds == NULL)
			break;

		D3DSURFACE_DESC rtDesc;
		if(FAILED(rt->GetDesc(&rtDesc)))
			break;
		if(rtDesc.MultiSampleType != D3DMULTISAMPLE_NONE)
		{
			Fail("el destino tiene antialias del juego (MSAA); DLAA lo sustituye, hay que apagarlo.");
			break;
		}

		WaitGpu();		// el cuadro anterior ya termino: se puede reusar la lista

		if(FAILED(s_dev9On12->UnwrapUnderlyingResource(rt, s_queue, IID_PPV_ARGS(&color))) || color == NULL)
		{
			Fail("no se pudo sacar el color como textura DirectX 12.");
			break;
		}
		colorFuera = true;
		if(FAILED(s_dev9On12->UnwrapUnderlyingResource(ds, s_queue, IID_PPV_ARGS(&prof))) || prof == NULL)
		{
			Fail("no se pudo sacar la profundidad como textura DirectX 12.");
			break;
		}
		profFuera = true;

		D3D12_RESOURCE_DESC cd = color->GetDesc(), pd = prof->GetDesc();
		if(cd.Width != pd.Width || cd.Height != pd.Height || cd.SampleDesc.Count != 1 || pd.SampleDesc.Count != 1 || cd.MipLevels != 1)
		{
			Log("DLAA: color %u x %u (niveles %u) y profundidad %u x %u no coinciden.", (unsigned int) cd.Width, cd.Height, (unsigned int) cd.MipLevels, (unsigned int) pd.Width, pd.Height);
			Fail("el color y la profundidad no tienen el mismo tamano.");
			break;
		}

		if(!s_ready || s_w != (unsigned int) cd.Width || s_h != cd.Height || s_colorFormat != cd.Format || s_depthFormat != pd.Format)
		{
			if(!CreateSized((unsigned int) cd.Width, cd.Height, cd.Format, pd.Format))
			{
				Fail("no se pudo crear DLAA para este tamano.");
				break;
			}
			vibrado = false;	// este cuadro se dibujo sin vibracion o con otro tamano: empieza el siguiente
		}

		if(!vibrado || s_fixed != 0)
		{
			s_havePrev = false;
			break;
		}

		// Reproyeccion: de la pantalla de este cuadro a la del anterior (solo camara)
		double m[16] = { 1, 0, 0, 0,  0, 1, 0, 0,  0, 0, 1, 0,  0, 0, 0, 1 };
		bool reinicio = !s_havePrev || (s_presentCount - s_lastEvalPresent) > 1;
		if(!reinicio && memcmp(s_vpCur, s_vpPrev, sizeof(s_vpCur)) != 0)
		{
			double inv[16];
			if(MatInv(s_vpCur, inv))
				MatMul(inv, s_vpPrev, m);
			else
				reinicio = true;
		}

		float k[24];
		for(int i = 0; i < 16; ++i)
			k[i] = (float) m[i];
		k[16] = (float) s_w;
		k[17] = (float) s_h;
		k[18] = 1.0f / (float) s_w;
		k[19] = 1.0f / (float) s_h;
		k[20] = k[21] = (float) s_signMv;
		k[22] = k[23] = 0.0f;

		s_alloc->Reset();
		s_list->Reset(s_alloc, NULL);

		// 1) Copias del color y de la profundidad
		Tr(color, D3D12_RESOURCE_STATE_COMMON, D3D12_RESOURCE_STATE_COPY_SOURCE);
		Tr(prof, D3D12_RESOURCE_STATE_COMMON, D3D12_RESOURCE_STATE_COPY_SOURCE);
		Tr(s_colorIn, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATE_COPY_DEST);
		Tr(s_depthCopy, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATE_COPY_DEST);
		s_list->CopyResource(s_colorIn, color);
		s_list->CopyResource(s_depthCopy, prof);
		Tr(s_colorIn, D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE);
		Tr(s_depthCopy, D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE);
		Tr(color, D3D12_RESOURCE_STATE_COPY_SOURCE, D3D12_RESOURCE_STATE_RENDER_TARGET);
		Tr(prof, D3D12_RESOURCE_STATE_COPY_SOURCE, D3D12_RESOURCE_STATE_COMMON);

		// 2) Vectores de movimiento de camara y profundidad en R32
		ID3D12DescriptorHeap *heaps[1] = { s_heap };
		s_list->SetDescriptorHeaps(1, heaps);
		s_list->SetComputeRootSignature(s_rootCS);
		s_list->SetPipelineState(s_psoCS);
		s_list->SetComputeRoot32BitConstants(0, 24, k, 0);
		s_list->SetComputeRootDescriptorTable(1, s_heap->GetGPUDescriptorHandleForHeapStart());
		s_list->Dispatch((s_w + 7) / 8, (s_h + 7) / 8, 1);
		Tr(s_mv, D3D12_RESOURCE_STATE_UNORDERED_ACCESS, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE);
		Tr(s_depthR32, D3D12_RESOURCE_STATE_UNORDERED_ACCESS, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE);

		// 3) DLAA
		NVSDK_NGX_D3D12_DLSS_Eval_Params ev;
		memset(&ev, 0, sizeof(ev));
		ev.Feature.pInColor = s_colorIn;
		ev.Feature.pInOutput = s_out;
		ev.pInDepth = s_depthR32;
		ev.pInMotionVectors = s_mv;
		ev.InJitterOffsetX = s_jx * (float) s_signJx;
		ev.InJitterOffsetY = s_jy * (float) s_signJy;
		ev.InRenderSubrectDimensions.Width = s_w;
		ev.InRenderSubrectDimensions.Height = s_h;
		ev.InReset = reinicio ? 1 : 0;
		ev.InMVScaleX = 1.0f;
		ev.InMVScaleY = 1.0f;
		NVSDK_NGX_Result r = NGX_D3D12_EVALUATE_DLSS_EXT(s_list, s_feature, s_params, &ev);

		// 4) El resultado, de vuelta al destino del juego
		Tr(s_mv, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATE_UNORDERED_ACCESS);
		bool hazOk = NVSDK_NGX_SUCCEED(r);
		Tr(s_depthR32, D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, hazOk ? D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE : D3D12_RESOURCE_STATE_UNORDERED_ACCESS);
		if(NVSDK_NGX_SUCCEED(r))
		{
			Tr(s_out, D3D12_RESOURCE_STATE_UNORDERED_ACCESS, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE);

			D3D12_CPU_DESCRIPTOR_HANDLE rtv = s_rtvHeap->GetCPUDescriptorHandleForHeapStart();
			s_dev12->CreateRenderTargetView(color, NULL, rtv);

			D3D12_GPU_DESCRIPTOR_HANDLE tabla = s_heap->GetGPUDescriptorHandleForHeapStart();
			tabla.ptr += 3 * (UINT64) s_heapStep;
			D3D12_VIEWPORT vp = { 0.0f, 0.0f, (float) s_w, (float) s_h, 0.0f, 1.0f };
			D3D12_RECT sc = { 0, 0, (LONG) s_w, (LONG) s_h };

			s_list->SetDescriptorHeaps(1, heaps);
			s_list->SetGraphicsRootSignature(s_rootBlit);
			s_list->SetPipelineState(s_psoBlit);
			{
				// Atmosfera: rayos del astro, neblina, brillo de las luces y haces
				float kk[32], atm[ROM_ATM_FLOATS];
				AtmLlena(kk, atm);
				memcpy(s_atmMap, atm, sizeof(atm));
				s_list->SetGraphicsRoot32BitConstants(0, 32, kk, 0);
				s_list->SetGraphicsRootConstantBufferView(2, s_atmBuf->GetGPUVirtualAddress());
			}
			s_list->SetGraphicsRootDescriptorTable(1, tabla);
			s_list->RSSetViewports(1, &vp);
			s_list->RSSetScissorRects(1, &sc);
			s_list->OMSetRenderTargets(1, &rtv, FALSE, NULL);
			s_list->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
			s_list->DrawInstanced(3, 1, 0, 0);

			Tr(s_out, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATE_UNORDERED_ACCESS);
			Tr(s_depthR32, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATE_UNORDERED_ACCESS);
		}
		Tr(color, D3D12_RESOURCE_STATE_RENDER_TARGET, D3D12_RESOURCE_STATE_COMMON);

		s_list->Close();
		ID3D12CommandList *listas[1] = { s_list };
		s_queue->ExecuteCommandLists(1, listas);
		s_queue->Signal(s_fence, ++s_fenceValue);
		enviado = true;

		if(NVSDK_NGX_FAILED(r))
		{
			Log("DLAA: NVIDIA rechazo el cuadro (0x%08X).", (unsigned int) r);
			Fail("NVIDIA rechazo el cuadro.");
			break;
		}

		memcpy(s_vpPrev, s_vpCur, sizeof(s_vpPrev));
		s_havePrev = true;
		s_lastEvalPresent = s_presentCount;
		if(++s_evalCount == 1)
			Log("DLAA: primer cuadro procesado a %u x %u.", s_w, s_h);
	} while(0);

	// Devolver las texturas a Direct3D 9: no las usa hasta que termine nuestra lista
	UINT64 valor = s_fenceValue;
	if(colorFuera)
		s_dev9On12->ReturnUnderlyingResource(rt, enviado ? 1 : 0, enviado ? &valor : NULL, enviado ? &s_fence : NULL);
	if(profFuera)
		s_dev9On12->ReturnUnderlyingResource(ds, enviado ? 1 : 0, enviado ? &valor : NULL, enviado ? &s_fence : NULL);
	ROM_RELEASE(color);
	ROM_RELEASE(prof);
	ROM_RELEASE(rt);
	ROM_RELEASE(ds);

	if(enviado)
	{
		QueryPerformanceCounter(&t1);
		QueryPerformanceFrequency(&frec);
		s_msSum += (double) (t1.QuadPart - t0.QuadPart) * 1000.0 / (double) frec.QuadPart;
		if(++s_msN >= 300)
		{
			s_msAvg100 = (int) (s_msSum / s_msN * 100.0);
			if(s_evalCount <= 300 || (s_evalCount % 6000) < 300)
				Log("DLAA: %u cuadros; %.2f ms de procesador por cuadro en promedio.", s_evalCount, s_msSum / s_msN);
			s_msSum = 0.0;
			s_msN = 0;
		}
	}
}

void RomDLSS_BeforeReset()
{
	WaitGpu();
	s_havePrev = false;
}

void RomDLSS_OnPresent()
{
	++s_presentCount;
}

int RomDLSS_Get(const char *nombre)
{
	if(nombre == NULL)
		return 0;
	RomDLSS_Wanted();	// lee las claves la primera vez
	if(strcmp(nombre, "dlaa") == 0)			return s_want ? 1 : 0;
	if(strcmp(nombre, "estado") == 0)
	{
		if(!s_want)			return 0;
		if(!s_dx12Active)	return 2;
		if(s_failed)		return 3;
		return 1;
	}
	if(strcmp(nombre, "ms") == 0)			return s_msAvg100;
	if(strcmp(nombre, "jx") == 0)			return s_signJx;
	if(strcmp(nombre, "jy") == 0)			return s_signJy;
	if(strcmp(nombre, "mv") == 0)			return s_signMv;
	if(strcmp(nombre, "exposicion") == 0)	return s_autoExposure;
	if(strcmp(nombre, "preset") == 0)		return s_preset;
	if(strcmp(nombre, "fijo") == 0)			return s_fixed;
	if(strcmp(nombre, "constante") == 0)	return s_const;
	if(strcmp(nombre, "atm") == 0)			return s_atmOn;
	if(strcmp(nombre, "atm:rayos") == 0)	return s_atmRayos;
	if(strcmp(nombre, "atm:niebla") == 0)	return s_atmNiebla;
	if(strcmp(nombre, "atm:brillo") == 0)	return s_atmBrillo;
	if(strcmp(nombre, "atm:haces") == 0)	return s_atmHaces;
	if(strcmp(nombre, "atm:cielo") == 0)	return s_atmCielo;
	if(strcmp(nombre, "atm:depura") == 0)	return s_atmDepura;
	return 0;
}

void RomDLSS_Set(const char *nombre, int valor)
{
	if(nombre == NULL)
		return;
	RomDLSS_Wanted();
	if(strcmp(nombre, "dlaa") == 0)
	{
		s_want = valor ? 1 : 0;
		s_failed = false;		// encenderlo otra vez vuelve a intentar
		s_havePrev = false;
		RomGfx_SetStartupKey("dlss", s_want);
	}
	else if(strcmp(nombre, "jx") == 0)		s_signJx = (valor > 0) - (valor < 0);
	else if(strcmp(nombre, "jy") == 0)		s_signJy = (valor > 0) - (valor < 0);
	else if(strcmp(nombre, "mv") == 0)		s_signMv = (valor > 0) - (valor < 0);
	else if(strcmp(nombre, "fijo") == 0)	s_fixed = (valor < -64 || valor > 64) ? 0 : valor;
	else if(strcmp(nombre, "constante") == 0)	s_const = (valor < -8 || valor > 8) ? 0 : valor;
	else if(strcmp(nombre, "atm") == 0)			AtmPon(&s_atmOn, "atm", valor ? 1 : 0);
	else if(strcmp(nombre, "atm:rayos") == 0)	AtmPon(&s_atmRayos, "atm rayos", AtmRango(valor, 0, 400));
	else if(strcmp(nombre, "atm:niebla") == 0)	AtmPon(&s_atmNiebla, "atm niebla", AtmRango(valor, 0, 400));
	else if(strcmp(nombre, "atm:brillo") == 0)	AtmPon(&s_atmBrillo, "atm brillo", AtmRango(valor, 0, 400));
	else if(strcmp(nombre, "atm:haces") == 0)	AtmPon(&s_atmHaces, "atm haces", AtmRango(valor, 0, 400));
	else if(strcmp(nombre, "atm:cielo") == 0)	AtmPon(&s_atmCielo, "atm cielo", AtmRango(valor, 1, 5000));
	else if(strcmp(nombre, "atm:depura") == 0)	s_atmDepura = valor ? 1 : 0;		// no se guarda
	else if(strcmp(nombre, "exposicion") == 0)
	{
		s_autoExposure = valor ? 1 : 0;
		RomGfx_SetStartupKey("dlaa auto exposure", s_autoExposure);
		s_ready = false;		// la funcion se vuelve a crear en el cuadro siguiente
	}
	else if(strcmp(nombre, "preset") == 0)
	{
		s_preset = (valor < 0 || valor > 15) ? 0 : valor;
		RomGfx_SetStartupKey("dlaa preset", s_preset);
		s_ready = false;
	}
}

// ************************************************************************************************
// Arranque y cierre
// ************************************************************************************************

// Saca la textura DirectX 12 que hay debajo de una superficie de Direct3D 9 y la describe.
static void DescribeSurface(const char *nombre, IDirect3DSurface9 *superficie)
{
	if(superficie == NULL)
	{
		Log("%s: no hay superficie.", nombre);
		return;
	}

	ID3D12Resource *recurso = NULL;
	HRESULT hr = s_dev9On12->UnwrapUnderlyingResource(superficie, s_queue, IID_PPV_ARGS(&recurso));
	if(FAILED(hr) || recurso == NULL)
	{
		Log("%s: no se pudo sacar como textura DirectX 12 (0x%08X).", nombre, (unsigned int) hr);
		return;
	}

	D3D12_RESOURCE_DESC d = recurso->GetDesc();
	Log("%s como textura DirectX 12: %u x %u, formato DXGI %d, muestras %u, banderas 0x%X.",
		nombre, (unsigned int) d.Width, d.Height, (int) d.Format, d.SampleDesc.Count, (unsigned int) d.Flags);

	recurso->Release();
	hr = s_dev9On12->ReturnUnderlyingResource(superficie, 0, NULL, NULL);
	if(FAILED(hr))
		Log("%s: AVISO, no se pudo devolver la textura (0x%08X).", nombre, (unsigned int) hr);
}

void RomDLSS_Startup(IUnknown *d3d9Device, unsigned int width, unsigned int height)
{
	if(d3d9Device == NULL || s_dev12 != NULL || s_ngxTried)
		return;
	s_ngxTried = true;
	s_devUnknown = d3d9Device;

	Log("---- Arranque de DLSS/DLAA, ventana %u x %u ----", width, height);

	// 1) El dispositivo DirectX 12 que hay debajo del Direct3D 9
	if(FAILED(d3d9Device->QueryInterface(__uuidof(IDirect3DDevice9On12), (void **) &s_dev9On12)) || s_dev9On12 == NULL)
	{
		Log("El dispositivo no es D3D9On12: sin DirectX 12 no hay DLSS.");
		return;
	}

	if(FAILED(s_dev9On12->GetD3D12Device(IID_PPV_ARGS(&s_dev12))) || s_dev12 == NULL)
	{
		Log("No se pudo sacar el ID3D12Device.");
		return;
	}
	Log("ID3D12Device obtenido.");

	// 2) Cola de ordenes propia (D3D9On12 la pide para prestar sus texturas)
	D3D12_COMMAND_QUEUE_DESC colaDesc;
	memset(&colaDesc, 0, sizeof(colaDesc));
	colaDesc.Type = D3D12_COMMAND_LIST_TYPE_DIRECT;
	if(FAILED(s_dev12->CreateCommandQueue(&colaDesc, IID_PPV_ARGS(&s_queue))) || s_queue == NULL)
	{
		Log("No se pudo crear la cola de ordenes DirectX 12.");
		return;
	}

	// 3) Las dos texturas que DLSS va a necesitar: color y profundidad
	if(SUCCEEDED(d3d9Device->QueryInterface(__uuidof(IDirect3DDevice9), (void **) &s_dev9)) && s_dev9 && width > 0)
	{
		IDirect3DSurface9 *sup = NULL;
		if(SUCCEEDED(s_dev9->GetBackBuffer(0, 0, D3DBACKBUFFER_TYPE_MONO, &sup)) && sup)
		{
			DescribeSurface("Back buffer", sup);
			sup->Release();
		}
		sup = NULL;
		if(SUCCEEDED(s_dev9->GetDepthStencilSurface(&sup)) && sup)
		{
			DescribeSurface("Profundidad", sup);
			sup->Release();
		}
	}

	// 4) NGX: carpeta del exe para buscar nvngx_dlss.dll y carpeta rom_ngx para sus bitacoras
	wchar_t carpeta[MAX_PATH];
	DWORD n = GetModuleFileNameW(NULL, carpeta, MAX_PATH);
	if(n == 0 || n >= MAX_PATH)
	{
		Log("No se pudo leer la carpeta del juego.");
		return;
	}
	wchar_t *barra = wcsrchr(carpeta, L'\\');
	if(barra)
		*barra = 0;

	wchar_t datos[MAX_PATH + 16];
	wcscpy(datos, carpeta);
	wcscat(datos, L"\\rom_ngx");
	CreateDirectoryW(datos, NULL);

	const wchar_t *rutas[1] = { carpeta };
	NVSDK_NGX_FeatureCommonInfo comun;
	memset(&comun, 0, sizeof(comun));
	comun.PathListInfo.Path = rutas;
	comun.PathListInfo.Length = 1;

	NVSDK_NGX_Result r = NVSDK_NGX_D3D12_Init_with_ProjectID(ROM_NGX_PROJECT_ID, NVSDK_NGX_ENGINE_TYPE_CUSTOM, "1.0", datos, s_dev12, &comun, NVSDK_NGX_Version_API);
	if(NVSDK_NGX_FAILED(r))
	{
		Log("NGX no arranco (0x%08X). Sin DLSS; el juego sigue igual.", (unsigned int) r);
		return;
	}
	s_ngxStarted = true;
	Log("NGX arranco.");

	r = NVSDK_NGX_D3D12_GetCapabilityParameters(&s_caps);
	if(NVSDK_NGX_FAILED(r) || s_caps == NULL)
	{
		Log("NGX no dio la lista de capacidades (0x%08X).", (unsigned int) r);
		return;
	}

	int disponible = 0, pideControlador = 0, initResult = 0;
	unsigned int verMayor = 0, verMenor = 0;
	s_caps->Get(NVSDK_NGX_Parameter_SuperSampling_Available, &disponible);
	s_caps->Get(NVSDK_NGX_Parameter_SuperSampling_NeedsUpdatedDriver, &pideControlador);
	s_caps->Get(NVSDK_NGX_Parameter_SuperSampling_MinDriverVersionMajor, &verMayor);
	s_caps->Get(NVSDK_NGX_Parameter_SuperSampling_MinDriverVersionMinor, &verMenor);
	s_caps->Get(NVSDK_NGX_Parameter_SuperSampling_FeatureInitResult, &initResult);

	Log("DLSS disponible: %s (resultado 0x%08X). Pide controlador nuevo: %s (minimo %u.%u).",
		disponible ? "SI" : "NO", (unsigned int) initResult, pideControlador ? "SI" : "no", verMayor, verMenor);

	if(!disponible)
		return;
	s_dlssAvailable = true;
}

void RomDLSS_Shutdown()
{
	if(s_dev12)
		ReleaseSized();
	if(s_params)
	{
		NVSDK_NGX_D3D12_DestroyParameters(s_params);
		s_params = NULL;
	}
	if(s_caps)
	{
		NVSDK_NGX_D3D12_DestroyParameters(s_caps);
		s_caps = NULL;
	}
	if(s_ngxStarted)
	{
		NVSDK_NGX_D3D12_Shutdown1(s_dev12);
		s_ngxStarted = false;
	}
	s_dlssAvailable = false;

	ROM_RELEASE(s_psoBlit);
	ROM_RELEASE(s_psoCS);
	ROM_RELEASE(s_rootBlit);
	ROM_RELEASE(s_rootCS);
	ROM_RELEASE(s_vsBlob);
	ROM_RELEASE(s_psBlob);
	s_atmMap = NULL;
	ROM_RELEASE(s_atmBuf);
	ROM_RELEASE(s_rtvHeap);
	ROM_RELEASE(s_heap);
	ROM_RELEASE(s_fence);
	ROM_RELEASE(s_list);
	ROM_RELEASE(s_alloc);
	if(s_event)
	{
		CloseHandle(s_event);
		s_event = NULL;
	}
	s_pipelineOk = false;

	ROM_RELEASE(s_queue);
	ROM_RELEASE(s_dev12);
	ROM_RELEASE(s_dev9On12);
	ROM_RELEASE(s_dev9);
	s_devUnknown = NULL;
}

// ---- Runes Of Mods (4 dic 2026): elegir el adaptador de DirectX 12 que si pinta ----
// Windows puede listar dos veces la misma tarjeta (dos LUID). D3D9On12 presenta copiando al
// escritorio y solo pinta si su dispositivo DirectX 12 vive en el mismo adaptador que usa el
// compositor; con el otro, Present responde bien y la ventana queda en negro. No hay forma de
// preguntarlo: se prueba. Ventanita de 48 x 48 en la esquina, unos cuadros de un color fijo,
// y se lee la pantalla. Se usa el primer adaptador que pinta; primero, el que escoge Windows.
#include <dxgi1_4.h>
#pragma comment(lib, "dxgi.lib")
#pragma comment(lib, "d3d12.lib")

typedef IDirect3D9 * (WINAPI *RomPFN9On12)(UINT sdk, D3D9ON12_ARGS *args, UINT n);

static LRESULT CALLBACK RomPruebaProc(HWND h, UINT m, WPARAM w, LPARAM l) { return DefWindowProcA(h, m, w, l); }

static bool RomPruebaColor(COLORREF c)
{
	int r = GetRValue(c), g = GetGValue(c), b = GetBValue(c);
	return r >= 150 && r <= 220 && g <= 60 && b >= 70 && b <= 140;		// se pinta (184, 24, 104)
}

static bool RomDX12_Pinta(RomPFN9On12 crear, ID3D12Device *dev12, const char *quien, int tam = 48, int estilo = 0, int prof = 0)
{
	static bool s_clase = false;
	if(!s_clase)
	{
		WNDCLASSA wc; memset(&wc, 0, sizeof(wc));
		wc.lpfnWndProc = RomPruebaProc; wc.hInstance = GetModuleHandleA(NULL); wc.lpszClassName = "RomPruebaDX12";
		wc.hbrBackground = (HBRUSH) GetStockObject(BLACK_BRUSH);
		RegisterClassA(&wc); s_clase = true;
	}
	HWND h = estilo ? CreateWindowExA(0, "RomPruebaDX12", "prueba", WS_OVERLAPPEDWINDOW, 0, 0, tam, tam, NULL, NULL, GetModuleHandleA(NULL), NULL) : CreateWindowExA(WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, "RomPruebaDX12", "", WS_POPUP, 0, 0, tam, tam, NULL, NULL, GetModuleHandleA(NULL), NULL);
	if(h == NULL) return false;
	ShowWindow(h, SW_SHOWNOACTIVATE);

	bool pinta = false; HRESULT hr = E_FAIL; COLORREF visto = 0, visto2 = 0;
	D3D9ON12_ARGS args; memset(&args, 0, sizeof(args));
	args.Enable9On12 = TRUE; args.pD3D12Device = dev12;
	IDirect3D9 *d3d = crear(D3D_SDK_VERSION, &args, 1);
	IDirect3DDevice9 *dev = NULL;
	if(d3d)
	{
		D3DPRESENT_PARAMETERS pp; memset(&pp, 0, sizeof(pp));
		pp.Windowed = TRUE; pp.SwapEffect = D3DSWAPEFFECT_DISCARD; pp.BackBufferFormat = D3DFMT_X8R8G8B8; pp.BackBufferWidth = tam; pp.BackBufferHeight = tam; if(prof) { pp.EnableAutoDepthStencil = TRUE; pp.AutoDepthStencilFormat = D3DFMT_D24S8; }
		pp.hDeviceWindow = h; pp.PresentationInterval = D3DPRESENT_INTERVAL_IMMEDIATE;
		hr = d3d->CreateDevice(0, D3DDEVTYPE_HAL, h, D3DCREATE_HARDWARE_VERTEXPROCESSING | D3DCREATE_FPU_PRESERVE | D3DCREATE_NOWINDOWCHANGES, &pp, &dev);
		if(SUCCEEDED(hr) && dev)
		{
			for(int i = 0; i < 14 && !pinta; ++i)
			{
				MSG m; while(PeekMessageA(&m, h, 0, 0, PM_REMOVE)) { TranslateMessage(&m); DispatchMessageA(&m); }
				dev->Clear(0, NULL, D3DCLEAR_TARGET, D3DCOLOR_XRGB(184, 24, 104), 1.0f, 0);
				dev->BeginScene(); dev->EndScene();
				dev->Present(NULL, NULL, NULL, NULL);
				Sleep(30);
				if(i >= 3)
				{
					HDC s = GetDC(NULL); visto = GetPixel(s, tam / 2, tam / 2); ReleaseDC(NULL, s);
					HDC wdc = GetDC(h); HDC mem = CreateCompatibleDC(wdc); HBITMAP bmp = CreateCompatibleBitmap(wdc, 48, 48); HGDIOBJ ant = SelectObject(mem, bmp);
					PrintWindow(h, mem, 2); visto2 = GetPixel(mem, 24, 24);
					SelectObject(mem, ant); DeleteObject(bmp); DeleteDC(mem); ReleaseDC(h, wdc);
					pinta = RomPruebaColor(visto) || RomPruebaColor(visto2);
				}
			}
			dev->Release();
		}
		d3d->Release();
	}
	DestroyWindow(h);
	Log("Prueba de pintado %d px estilo %d prof %d, %s: CreateDevice 0x%08X, pantalla (%d, %d, %d), ventana (%d, %d, %d): %s.", tam, estilo, prof, quien, (unsigned) hr,
		GetRValue(visto), GetGValue(visto), GetBValue(visto), GetRValue(visto2), GetGValue(visto2), GetBValue(visto2), pinta ? "PINTA" : "no pinta");
	return pinta;
}

IUnknown *RomDX12_ElegirDispositivo(void *crearFn)
{
	// 4 dic 2026, medido en Atlas: Windows lista dos adaptadores "NVIDIA GeForce RTX 2070 SUPER":
	// el 0 (con la pantalla) y un gemelo sin salidas (el de la pantalla virtual). Ese dia D3D9On12
	// sobre el adaptador 0 presentaba en negro (Present respondia bien) y sobre el gemelo pintaba;
	// Direct3D 9, 11 y 12 nativos pintaban en los dos. La causa del negro no se encontro.
	// Regla: si hay un gemelo sin salidas, DirectX 12 se abre sobre el. Sin gemelo, lo que escoja Windows.
	// Para forzar: variable ROM_DX12_ADAPTADOR = N, o clave "dx12 adapter" = N + 1 en client.config.ini
	// (0 = automatico, 1 = adaptador 0, 2 = adaptador 1...; -1 en la variable = el que escoja Windows).
	RomPFN9On12 crear = (RomPFN9On12) crearFn;
	if(crear == NULL) return NULL;
	{ char v[200]; if(GetEnvironmentVariableA("ROM_DX12_PRUEBA", v, sizeof(v)) > 0) { for(char *q = strtok(v, ","); q; q = strtok(NULL, ",")) { int tam = atoi(q); int est = strchr(q, 'v') ? 1 : 0; int pr = strchr(q, 'p') ? 1 : 0; RomDX12_Pinta(crear, NULL, "Windows", tam, est, pr); } } }

	int forzado = RomGfx_StartupKey("dx12 adapter") - 1;		// -1 = automatico
	bool windows = false;
	{ char v[16]; if(GetEnvironmentVariableA("ROM_DX12_ADAPTADOR", v, sizeof(v)) > 0) { forzado = atoi(v); if(forzado < 0) windows = true; } }
	if(windows) { Log("Adaptador de DirectX 12: el que escoge Windows (pedido por variable)."); return NULL; }

	IDXGIFactory1 *fab = NULL;
	if(FAILED(CreateDXGIFactory1(__uuidof(IDXGIFactory1), (void **) &fab)) || fab == NULL) return NULL;

	DXGI_ADAPTER_DESC1 de[8]; int salidas[8]; int n = 0;
	IDXGIAdapter1 *ad = NULL;
	for(UINT i = 0; n < 8 && fab->EnumAdapters1(i, &ad) == S_OK; ++i)
	{
		ad->GetDesc1(&de[n]); salidas[n] = 0;
		IDXGIOutput *o = NULL; while(ad->EnumOutputs(salidas[n], &o) == S_OK) { o->Release(); ++salidas[n]; }
		Log("Adaptador %d: %ls, LUID %08X:%08X, salidas %d%s.", n, de[n].Description, (unsigned) de[n].AdapterLuid.HighPart, (unsigned) de[n].AdapterLuid.LowPart, salidas[n], (de[n].Flags & DXGI_ADAPTER_FLAG_SOFTWARE) ? ", por programa" : "");
		ad->Release(); ++n;
	}

	int elegido = -1;
	if(forzado >= 0 && forzado < n) elegido = forzado;
	// Sin regla automatica: con un dispositivo de otro adaptador Windows cae a Direct3D 9 sin avisar (medido el 4 dic 2026).

	ID3D12Device *d = NULL;
	if(elegido >= 0 && fab->EnumAdapters1((UINT) elegido, &ad) == S_OK)
	{
		if(FAILED(D3D12CreateDevice(ad, D3D_FEATURE_LEVEL_11_0, __uuidof(ID3D12Device), (void **) &d))) d = NULL;
		ad->Release();
	}
	fab->Release();
	if(d) Log("DirectX 12 se abre sobre el adaptador %d (%s).", elegido, "forzado");
	else Log("DirectX 12 se abre sobre el adaptador que escoge Windows.");
	
	return d;
}

// ************************************************************************************************
// Runes Of Mods (23 dic 2026): presentar con una cadena propia de DirectX 12
//
// El Present de D3D9On12 falla en algunos equipos: en ventana responde bien pero no pinta (negro), y
// en pantalla completa exclusiva se queda parado al abrir. DirectX 12 nativo si pinta. Aqui, en cada
// cuadro, se saca el back buffer de Direct3D 9 como textura DirectX 12, se dibuja en una cadena DXGI
// nuestra (flip) y se devuelve. La cadena vive en una ventana hija que cubre la del juego y deja pasar
// el raton. Si algo falla, RomDX12_Presenta responde 0 y el motor presenta como siempre.
// ************************************************************************************************
#define ROM_PR_CUADROS 3

static bool						s_prFallo = false;
static HWND						s_prPadre = NULL, s_prVentana = NULL;
static IDirect3DDevice9On12		*s_pr9 = NULL;
static ID3D12Device				*s_prDev = NULL;
static ID3D12CommandQueue		*s_prCola = NULL;
static IDXGISwapChain3			*s_prCadena = NULL;
static ID3D12CommandAllocator	*s_prAlloc[ROM_PR_CUADROS] = { NULL };
static UINT64					s_prAllocValor[ROM_PR_CUADROS] = { 0 };
static ID3D12GraphicsCommandList *s_prLista = NULL;
static ID3D12Resource			*s_prBufer[ROM_PR_CUADROS] = { NULL };
static ID3D12DescriptorHeap		*s_prRtv = NULL, *s_prSrv = NULL;
static UINT						s_prRtvPaso = 0, s_prSrvPaso = 0;
static ID3D12RootSignature		*s_prRaiz = NULL;
static ID3D12PipelineState		*s_prPso = NULL;
static ID3D12Fence				*s_prValla = NULL;
static HANDLE					s_prEvento = NULL;
static UINT64					s_prValor = 0;
static ID3D12Resource			*s_prSinMsaa = NULL;		// solo si el juego lleva antialias propio (MSAA)
static unsigned int				s_prW = 0, s_prH = 0, s_prTurno = 0, s_prVentW = 0, s_prVentH = 0;
static bool						s_prRasgado = false;		// presentar sin esperar al monitor

static const char *SHADER_PR_VS =
	"struct V { float4 p : SV_Position; float2 t : TEXCOORD0; };\n"
	"V main(uint i : SV_VertexID) { V o; o.t = float2((i << 1) & 2, i & 2); o.p = float4(o.t * float2(2, -2) + float2(-1, 1), 0, 1); return o; }\n";
static const char *SHADER_PR_PS =
	"Texture2D<float4> T : register(t0); SamplerState S : register(s0);\n"
	"float4 main(float4 p : SV_Position, float2 t : TEXCOORD0) : SV_Target { return float4(T.SampleLevel(S, t, 0).rgb, 1); }\n";

static LRESULT CALLBACK RomPrProc(HWND h, UINT m, WPARAM w, LPARAM l)
{
	if(m == WM_NCHITTEST) return HTTRANSPARENT;
	if(m == WM_ERASEBKGND) return 1;
	if(m == WM_PAINT) { ValidateRect(h, NULL); return 0; }
	return DefWindowProcA(h, m, w, l);
}

static void PrEspera(UINT64 valor)
{
	if(s_prValla && s_prEvento && s_prValla->GetCompletedValue() < valor && SUCCEEDED(s_prValla->SetEventOnCompletion(valor, s_prEvento)))
		WaitForSingleObject(s_prEvento, 5000);
}

static void PrSueltaBuferes()
{
	for(int i = 0; i < ROM_PR_CUADROS; ++i)
		ROM_RELEASE(s_prBufer[i]);
	ROM_RELEASE(s_prSinMsaa);
}

static bool PrTomaBuferes()
{
	for(int i = 0; i < ROM_PR_CUADROS; ++i)
	{
		if(FAILED(s_prCadena->GetBuffer(i, IID_PPV_ARGS(&s_prBufer[i]))))
			return false;
		D3D12_CPU_DESCRIPTOR_HANDLE h = s_prRtv->GetCPUDescriptorHandleForHeapStart();
		h.ptr += (SIZE_T) i * s_prRtvPaso;
		s_prDev->CreateRenderTargetView(s_prBufer[i], NULL, h);
	}
	return true;
}

static void RomPresenta_Suelta()
{
	PrEspera(s_prValor);
	PrSueltaBuferes();
	ROM_RELEASE(s_prPso);
	ROM_RELEASE(s_prRaiz);
	ROM_RELEASE(s_prRtv);
	ROM_RELEASE(s_prSrv);
	ROM_RELEASE(s_prLista);
	for(int i = 0; i < ROM_PR_CUADROS; ++i)
	{
		ROM_RELEASE(s_prAlloc[i]);
		s_prAllocValor[i] = 0;
	}
	ROM_RELEASE(s_prCadena);
	ROM_RELEASE(s_prValla);
	ROM_RELEASE(s_prCola);
	ROM_RELEASE(s_prDev);
	ROM_RELEASE(s_pr9);
	if(s_prEvento) { CloseHandle(s_prEvento); s_prEvento = NULL; }
	if(s_prVentana) { DestroyWindow(s_prVentana); s_prVentana = NULL; }
	s_prW = s_prH = s_prVentW = s_prVentH = 0;
	s_prValor = 0;
}

static bool PrFalla(const char *donde, HRESULT hr)
{
	Log("Cadena propia: fallo en %s (0x%08X). Se presenta con D3D9On12, como antes.", donde, (unsigned int) hr);
	s_prFallo = true;
	RomPresenta_Suelta();
	return false;
}

static bool PrArranca(IUnknown *dev9, HWND padre, unsigned int w, unsigned int h)
{
	HRESULT hr = dev9->QueryInterface(__uuidof(IDirect3DDevice9On12), (void **) &s_pr9);
	if(FAILED(hr) || s_pr9 == NULL) return PrFalla("IDirect3DDevice9On12", hr);
	if(FAILED(hr = s_pr9->GetD3D12Device(IID_PPV_ARGS(&s_prDev)))) return PrFalla("GetD3D12Device", hr);

	D3D12_COMMAND_QUEUE_DESC qd; memset(&qd, 0, sizeof(qd));
	qd.Type = D3D12_COMMAND_LIST_TYPE_DIRECT;
	if(FAILED(hr = s_prDev->CreateCommandQueue(&qd, IID_PPV_ARGS(&s_prCola)))) return PrFalla("la cola", hr);

	// Ventana hija que cubre la del juego: la del juego ya tiene la cadena de D3D9On12 y no admite otra
	static bool clase = false;
	if(!clase)
	{
		WNDCLASSA wc; memset(&wc, 0, sizeof(wc));
		wc.lpfnWndProc = RomPrProc; wc.hInstance = GetModuleHandleA(NULL); wc.lpszClassName = "RomPantallaDX12";
		RegisterClassA(&wc);
		clase = true;
	}
	RECT rc; GetClientRect(padre, &rc);
	s_prVentW = rc.right; s_prVentH = rc.bottom;
	s_prPadre = padre;
	s_prVentana = CreateWindowExA(WS_EX_NOPARENTNOTIFY, "RomPantallaDX12", "", WS_CHILD | WS_VISIBLE | WS_DISABLED, 0, 0, rc.right, rc.bottom, padre, NULL, GetModuleHandleA(NULL), NULL);
	if(s_prVentana == NULL) return PrFalla("la ventana", HRESULT_FROM_WIN32(GetLastError()));

	IDXGIFactory4 *fab = NULL;
	if(FAILED(hr = CreateDXGIFactory1(IID_PPV_ARGS(&fab)))) return PrFalla("la fabrica DXGI", hr);
	{
		IDXGIFactory5 *f5 = NULL; BOOL si = FALSE;
		if(SUCCEEDED(fab->QueryInterface(IID_PPV_ARGS(&f5))))
		{
			if(FAILED(f5->CheckFeatureSupport(DXGI_FEATURE_PRESENT_ALLOW_TEARING, &si, sizeof(si)))) si = FALSE;
			f5->Release();
		}
		s_prRasgado = (si != FALSE);
	}
	DXGI_SWAP_CHAIN_DESC1 sd; memset(&sd, 0, sizeof(sd));
	sd.Width = w; sd.Height = h;
	sd.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
	sd.SampleDesc.Count = 1;
	sd.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
	sd.BufferCount = ROM_PR_CUADROS;
	sd.SwapEffect = DXGI_SWAP_EFFECT_FLIP_DISCARD;
	sd.Scaling = DXGI_SCALING_STRETCH;
	sd.Flags = s_prRasgado ? DXGI_SWAP_CHAIN_FLAG_ALLOW_TEARING : 0;
	IDXGISwapChain1 *sc = NULL;
	hr = fab->CreateSwapChainForHwnd(s_prCola, s_prVentana, &sd, NULL, NULL, &sc);
	if(SUCCEEDED(hr))
	{
		fab->MakeWindowAssociation(padre, DXGI_MWA_NO_WINDOW_CHANGES | DXGI_MWA_NO_ALT_ENTER);
		fab->MakeWindowAssociation(s_prVentana, DXGI_MWA_NO_WINDOW_CHANGES | DXGI_MWA_NO_ALT_ENTER);
		hr = sc->QueryInterface(IID_PPV_ARGS(&s_prCadena));
		sc->Release();
	}
	fab->Release();
	if(FAILED(hr)) return PrFalla("la cadena", hr);

	D3D12_DESCRIPTOR_HEAP_DESC hd; memset(&hd, 0, sizeof(hd));
	hd.NumDescriptors = ROM_PR_CUADROS; hd.Type = D3D12_DESCRIPTOR_HEAP_TYPE_RTV;
	if(FAILED(hr = s_prDev->CreateDescriptorHeap(&hd, IID_PPV_ARGS(&s_prRtv)))) return PrFalla("la tabla RTV", hr);
	hd.Type = D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV; hd.Flags = D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE;
	if(FAILED(hr = s_prDev->CreateDescriptorHeap(&hd, IID_PPV_ARGS(&s_prSrv)))) return PrFalla("la tabla SRV", hr);
	s_prRtvPaso = s_prDev->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
	s_prSrvPaso = s_prDev->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV);

	for(int i = 0; i < ROM_PR_CUADROS; ++i)
		if(FAILED(hr = s_prDev->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, IID_PPV_ARGS(&s_prAlloc[i])))) return PrFalla("las ordenes", hr);
	if(FAILED(hr = s_prDev->CreateCommandList(0, D3D12_COMMAND_LIST_TYPE_DIRECT, s_prAlloc[0], NULL, IID_PPV_ARGS(&s_prLista)))) return PrFalla("la lista", hr);
	s_prLista->Close();
	if(FAILED(hr = s_prDev->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&s_prValla)))) return PrFalla("la valla", hr);
	s_prEvento = CreateEventA(NULL, FALSE, FALSE, NULL);

	// Sombreador que copia el cuadro (el formato del juego, B8G8R8X8, no se puede copiar directo a la cadena)
	HMODULE compilador = LoadLibraryA("d3dcompiler_47.dll");
	HMODULE d3d12 = GetModuleHandleA("d3d12.dll");
	RomD3DCompileFn compilar = compilador ? (RomD3DCompileFn) GetProcAddress(compilador, "D3DCompile") : NULL;
	RomSerializeRootFn serializar = d3d12 ? (RomSerializeRootFn) GetProcAddress(d3d12, "D3D12SerializeRootSignature") : NULL;
	if(compilar == NULL || serializar == NULL) return PrFalla("d3dcompiler_47.dll", E_FAIL);

	D3D12_DESCRIPTOR_RANGE rango; memset(&rango, 0, sizeof(rango));
	rango.RangeType = D3D12_DESCRIPTOR_RANGE_TYPE_SRV; rango.NumDescriptors = 1;
	D3D12_ROOT_PARAMETER par; memset(&par, 0, sizeof(par));
	par.ParameterType = D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE;
	par.DescriptorTable.NumDescriptorRanges = 1; par.DescriptorTable.pDescriptorRanges = &rango;
	par.ShaderVisibility = D3D12_SHADER_VISIBILITY_PIXEL;
	D3D12_STATIC_SAMPLER_DESC mu; memset(&mu, 0, sizeof(mu));
	mu.Filter = D3D12_FILTER_MIN_MAG_LINEAR_MIP_POINT;
	mu.AddressU = mu.AddressV = mu.AddressW = D3D12_TEXTURE_ADDRESS_MODE_CLAMP;
	mu.ComparisonFunc = D3D12_COMPARISON_FUNC_ALWAYS;
	mu.ShaderVisibility = D3D12_SHADER_VISIBILITY_PIXEL;
	D3D12_ROOT_SIGNATURE_DESC rd; memset(&rd, 0, sizeof(rd));
	rd.NumParameters = 1; rd.pParameters = &par; rd.NumStaticSamplers = 1; rd.pStaticSamplers = &mu;
	ID3DBlob *blob = NULL, *errores = NULL;
	hr = serializar(&rd, D3D_ROOT_SIGNATURE_VERSION_1, &blob, &errores);
	if(SUCCEEDED(hr))
		hr = s_prDev->CreateRootSignature(0, blob->GetBufferPointer(), blob->GetBufferSize(), IID_PPV_ARGS(&s_prRaiz));
	ROM_RELEASE(blob);
	ROM_RELEASE(errores);
	if(FAILED(hr)) return PrFalla("la firma", hr);

	ID3DBlob *vs = NULL, *ps = NULL;
	if(!Compile(compilar, SHADER_PR_VS, "vs_5_0", &vs) || !Compile(compilar, SHADER_PR_PS, "ps_5_0", &ps))
	{
		ROM_RELEASE(vs);
		return PrFalla("los sombreadores", E_FAIL);
	}
	D3D12_GRAPHICS_PIPELINE_STATE_DESC gd; memset(&gd, 0, sizeof(gd));
	gd.pRootSignature = s_prRaiz;
	gd.VS.pShaderBytecode = vs->GetBufferPointer(); gd.VS.BytecodeLength = vs->GetBufferSize();
	gd.PS.pShaderBytecode = ps->GetBufferPointer(); gd.PS.BytecodeLength = ps->GetBufferSize();
	gd.BlendState.RenderTarget[0].RenderTargetWriteMask = D3D12_COLOR_WRITE_ENABLE_ALL;
	gd.SampleMask = 0xFFFFFFFF;
	gd.RasterizerState.FillMode = D3D12_FILL_MODE_SOLID;
	gd.RasterizerState.CullMode = D3D12_CULL_MODE_NONE;
	gd.RasterizerState.DepthClipEnable = TRUE;
	gd.PrimitiveTopologyType = D3D12_PRIMITIVE_TOPOLOGY_TYPE_TRIANGLE;
	gd.NumRenderTargets = 1;
	gd.RTVFormats[0] = DXGI_FORMAT_B8G8R8A8_UNORM;
	gd.SampleDesc.Count = 1;
	hr = s_prDev->CreateGraphicsPipelineState(&gd, IID_PPV_ARGS(&s_prPso));
	ROM_RELEASE(vs);
	ROM_RELEASE(ps);
	if(FAILED(hr)) return PrFalla("el dibujo", hr);

	if(!PrTomaBuferes()) return PrFalla("los buferes", E_FAIL);
	s_prW = w; s_prH = h;
	Log("Cadena propia de DirectX 12 lista: %u x %u, ventana %u x %u, sin espera %s.", w, h, s_prVentW, s_prVentH, s_prRasgado ? "si" : "no");
	return true;
}

static void PrTr(ID3D12Resource *r, D3D12_RESOURCE_STATES antes, D3D12_RESOURCE_STATES despues)
{
	D3D12_RESOURCE_BARRIER b; memset(&b, 0, sizeof(b));
	b.Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION;
	b.Transition.pResource = r;
	b.Transition.Subresource = D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES;
	b.Transition.StateBefore = antes;
	b.Transition.StateAfter = despues;
	s_prLista->ResourceBarrier(1, &b);
}

// dev9: IDirect3DDevice9; superficie: su back buffer; ventana: HWND del juego; espera: 1 = al ritmo del monitor.
// Responde 1 si el cuadro ya quedo presentado.
int RomDX12_Presenta(IUnknown *dev9, IUnknown *superficie, void *ventana, int espera)
{
	if(s_prFallo || !s_dx12Active || dev9 == NULL || superficie == NULL || ventana == NULL)
		return 0;

	IDirect3DSurface9 *sup = NULL;
	if(FAILED(superficie->QueryInterface(__uuidof(IDirect3DSurface9), (void **) &sup)) || sup == NULL)
		return 0;
	D3DSURFACE_DESC d;
	if(FAILED(sup->GetDesc(&d)) || d.Width == 0 || d.Height == 0) { sup->Release(); return 0; }

	if(s_prCadena == NULL && !PrArranca(dev9, (HWND) ventana, d.Width, d.Height)) { sup->Release(); return 0; }

	HRESULT hr;
	if(s_prW != d.Width || s_prH != d.Height)
	{
		PrEspera(s_prValor);
		PrSueltaBuferes();
		hr = s_prCadena->ResizeBuffers(ROM_PR_CUADROS, d.Width, d.Height, DXGI_FORMAT_B8G8R8A8_UNORM, s_prRasgado ? DXGI_SWAP_CHAIN_FLAG_ALLOW_TEARING : 0);
		if(FAILED(hr) || !PrTomaBuferes()) { sup->Release(); PrFalla("el cambio de tamano", hr); return 0; }
		s_prW = d.Width; s_prH = d.Height;
		Log("Cadena propia: %u x %u.", s_prW, s_prH);
	}
	RECT rc; GetClientRect(s_prPadre, &rc);
	if(rc.right > 0 && rc.bottom > 0 && ((unsigned int) rc.right != s_prVentW || (unsigned int) rc.bottom != s_prVentH))
	{
		s_prVentW = rc.right; s_prVentH = rc.bottom;
		SetWindowPos(s_prVentana, HWND_TOP, 0, 0, rc.right, rc.bottom, SWP_NOACTIVATE | SWP_NOREDRAW);
	}

	unsigned int t = s_prTurno; s_prTurno = (s_prTurno + 1) % ROM_PR_CUADROS;
	PrEspera(s_prAllocValor[t]);

	ID3D12Resource *color = NULL;
	hr = s_pr9->UnwrapUnderlyingResource(sup, s_prCola, IID_PPV_ARGS(&color));
	if(FAILED(hr) || color == NULL) { sup->Release(); PrFalla("sacar el cuadro", hr); return 0; }
	D3D12_RESOURCE_DESC cd = color->GetDesc();

	s_prAlloc[t]->Reset();
	s_prLista->Reset(s_prAlloc[t], s_prPso);

	ID3D12Resource *fuente = color;
	if(cd.SampleDesc.Count > 1)
	{
		if(s_prSinMsaa == NULL)
		{
			D3D12_HEAP_PROPERTIES hp; memset(&hp, 0, sizeof(hp)); hp.Type = D3D12_HEAP_TYPE_DEFAULT;
			D3D12_RESOURCE_DESC td = cd;
			td.SampleDesc.Count = 1; td.SampleDesc.Quality = 0; td.Alignment = 0; td.MipLevels = 1;
			td.Flags = D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
			s_prDev->CreateCommittedResource(&hp, D3D12_HEAP_FLAG_NONE, &td, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE, NULL, IID_PPV_ARGS(&s_prSinMsaa));
		}
		if(s_prSinMsaa)
		{
			PrTr(color, D3D12_RESOURCE_STATE_COMMON, D3D12_RESOURCE_STATE_RESOLVE_SOURCE);
			PrTr(s_prSinMsaa, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATE_RESOLVE_DEST);
			s_prLista->ResolveSubresource(s_prSinMsaa, 0, color, 0, cd.Format);
			PrTr(s_prSinMsaa, D3D12_RESOURCE_STATE_RESOLVE_DEST, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE);
			PrTr(color, D3D12_RESOURCE_STATE_RESOLVE_SOURCE, D3D12_RESOURCE_STATE_COMMON);
			fuente = s_prSinMsaa;
		}
	}
	else
		PrTr(color, D3D12_RESOURCE_STATE_COMMON, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE);

	D3D12_CPU_DESCRIPTOR_HANDLE sc = s_prSrv->GetCPUDescriptorHandleForHeapStart(); sc.ptr += (SIZE_T) t * s_prSrvPaso;
	D3D12_GPU_DESCRIPTOR_HANDLE sg = s_prSrv->GetGPUDescriptorHandleForHeapStart(); sg.ptr += (UINT64) t * s_prSrvPaso;
	s_prDev->CreateShaderResourceView(fuente, NULL, sc);

	UINT i = s_prCadena->GetCurrentBackBufferIndex();
	D3D12_CPU_DESCRIPTOR_HANDLE rtv = s_prRtv->GetCPUDescriptorHandleForHeapStart(); rtv.ptr += (SIZE_T) i * s_prRtvPaso;
	PrTr(s_prBufer[i], D3D12_RESOURCE_STATE_PRESENT, D3D12_RESOURCE_STATE_RENDER_TARGET);
	D3D12_VIEWPORT vp = { 0.0f, 0.0f, (float) s_prW, (float) s_prH, 0.0f, 1.0f };
	D3D12_RECT re = { 0, 0, (LONG) s_prW, (LONG) s_prH };
	ID3D12DescriptorHeap *tablas[1] = { s_prSrv };
	s_prLista->SetDescriptorHeaps(1, tablas);
	s_prLista->SetGraphicsRootSignature(s_prRaiz);
	s_prLista->SetGraphicsRootDescriptorTable(0, sg);
	s_prLista->RSSetViewports(1, &vp);
	s_prLista->RSSetScissorRects(1, &re);
	s_prLista->OMSetRenderTargets(1, &rtv, FALSE, NULL);
	s_prLista->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
	s_prLista->DrawInstanced(3, 1, 0, 0);
	PrTr(s_prBufer[i], D3D12_RESOURCE_STATE_RENDER_TARGET, D3D12_RESOURCE_STATE_PRESENT);
	if(fuente == color)
		PrTr(color, D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATE_COMMON);
	s_prLista->Close();

	ID3D12CommandList *listas[1] = { s_prLista };
	s_prCola->ExecuteCommandLists(1, listas);
	s_prCola->Signal(s_prValla, ++s_prValor);
	UINT64 valor = s_prValor;
	s_pr9->ReturnUnderlyingResource(sup, 1, &valor, &s_prValla);
	color->Release();
	sup->Release();

	hr = s_prCadena->Present(espera ? 1 : 0, (!espera && s_prRasgado) ? DXGI_PRESENT_ALLOW_TEARING : 0);
	s_prCola->Signal(s_prValla, ++s_prValor);
	s_prAllocValor[t] = s_prValor;
	if(FAILED(hr))
	{
		Log("Cadena propia: Present respondio 0x%08X, dispositivo 0x%08X.", (unsigned int) hr, (unsigned int) s_prDev->GetDeviceRemovedReason());
		PrFalla("Present", hr);
		return 0;
	}
	return 1;
}

void RomDX12_PresentaEspera()
{
	PrEspera(s_prValor);
}

void RomDX12_PresentaSuelta()
{
	RomPresenta_Suelta();
}
