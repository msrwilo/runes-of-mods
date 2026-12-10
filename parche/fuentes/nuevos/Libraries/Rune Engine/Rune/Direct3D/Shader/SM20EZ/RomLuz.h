#pragma once

// Runes Of Mods S1 y S2 (3 dic 2026): luz por pixel y sombras del sol con sombreadores modelo 3.
// Cada sombreador del juego (objetos, personajes, ropa tenida) lleva su fuente de siempre con bloques
// "#ifdef ROM_PIXEL". Aqui se compila esa misma fuente otras dos veces, en vs_3_0 / ps_3_0:
//   - con ROM_PIXEL: el vertice ya no calcula la luz, pasa normal y posicion, y el pixel hace la cuenta
//     y consulta el mapa de sombras del sol (RomSombra.h);
//   - con ROM_PIXEL y ROM_SOMBRA: la pareja que dibuja el mapa de sombras (solo la distancia al sol).
// Si algo no compila, se anota en rom_luz.log y el juego sigue con el sombreador original.
// Ajustes: "pixellight:enable" (0 apaga todo esto), "sunshadow:enable", "pixellight:debug".

#include <string>
#include <stdio.h>

#include "../../../Direct3D/Engine/RuEngineD3D.h"
#include "../../../Engine/Base/RuEngine_Settings.h"
#include "../../../Renderer/RendererNode/RomSombra.h"

#pragma managed(push, off)

// Registros del pixel: c8 a c24 = copia de las constantes de luz del vertice (c10 a c26);
// c25 a c28 = matriz del mapa de sombras; c29 = (1/lado, sesgo, fuerza, hay mapa); c30 = (depuracion, 0, 0, 0).
#define ROM_LUZ_REGISTRO_PS		8
#define ROM_LUZ_NUM_REGISTROS	17
#define ROM_LUZ_MUESTRA_SOMBRA	7

inline void RomLuz_Log(const char *titulo, const char *detalle)
{
	FILE *f = fopen("rom_luz.log", "a");
	if(f)
	{
		fprintf(f, "%s: %s\n", titulo, detalle ? detalle : "");
		fclose(f);
	}
}

inline const char *RomLuz_FuenteVS()
{
	return
	"#define ROM_PIXEL 1\n"
	"float4 g_romSolMundo : register(c24);\n"		// direccion hacia el sol, en el mundo (en el mapa de sombras: renglon Y de la matriz)
	"float4 g_romMX : register(c20);\n"				// solo en el mapa de sombras: renglones X y Z de mundo -> mapa
	"float4 g_romMZ : register(c31);\n";
}

inline const char *RomLuz_FuentePS()
{
	return
	"#define ROM_PIXEL 1\n"
	"float4 g_romLuz[17] : register(c8);\n"
	"// [0] ambiente, [1..9] armonicos, [11] direccion del brillo, [12] color del brillo, [13] luz propia\n"
	"float4x4 g_romSM : register(c25);\n"
	"float4 g_romSP : register(c29);\n"
	"float4 g_romDep : register(c30);\n"
	"#ifndef ROM_MAPA_S\n"
	"#define ROM_MAPA_S s7\n"
	"#endif\n"
	"sampler2D texRomSombra : register(ROM_MAPA_S);\n"
	"// S4: relieve sacado de la textura de color. g_romDep.y = altura en unidades del mundo (0 = apagado).\n"
	"// n y p van en el mismo espacio; alto es el claro-oscuro de la textura (0 a 1).\n"
	"float4 g_romSolPx : register(c31);\n"
	"float3 RomRelieve(float3 n, float3 p, float2 dh)\n"
	"{\n"
	"	float3 dpx = ddx(p);\n"
	"	float3 dpy = ddy(p);\n"
	"	float dhx = dh.x;\n"
	"	float dhy = dh.y;\n"
	"	float3 r1 = cross(dpy, n);\n"
	"	float3 r2 = cross(n, dpx);\n"
	"	float det = dot(dpx, r1);\n"
	"	float3 g = sign(det) * (dhx * r1 + dhy * r2);\n"
	"	return normalize(abs(det) * n - g_romDep.y * g + n * 0.000001f);\n"
	"}\n"
	"// M5: ruido suave (0 a 1) calculado con la posicion; g_romDep.z = cuanto se rompe la repeticion del suelo.\n"
	"float RomAzar(float2 p) { return frac(sin(dot(p, float2(127.1f, 311.7f))) * 43758.5453f); }\n"
	"float RomRuido(float2 p)\n"
	"{\n"
	"	float2 i = floor(p);\n"
	"	float2 f = frac(p);\n"
	"	f = f * f * (3.0f - 2.0f * f);\n"
	"	return lerp(lerp(RomAzar(i), RomAzar(i + float2(1.0f, 0.0f)), f.x), lerp(RomAzar(i + float2(0.0f, 1.0f)), RomAzar(i + float2(1.0f, 1.0f)), f.x), f.y);\n"
	"}\n"
	"// S3: fuentes de luz. [i].xyz = posicion en el mundo, .w = 1 / alcance; color ya con su fuerza.\n"
	"float4 g_romPL[12] : register(c54);\n"
	"float4 g_romPC[12] : register(c66);\n"
	"float4x3 g_romVista : register(c48);\n"
	"// S6: clima. g_romClima.x = nieve que cubre (0 a 1), .y = mojado (0 a 1); g_romCam = camara en el mundo.\n"
	"float4 g_romClima : register(c51);\n"
	"float4 g_romCam : register(c52);\n"
	"float4 g_romNoche : register(c53);\n"
	"static float3 g_romNieveColor = float3(0.0f, 0.0f, 0.0f);\n"
	"static float g_romNieveK = 0.0f;\n"
	"// luz de cristales, antorchas y hechizos que cae en este pixel; las paredes con mapa de luz la suman aparte (no la multiplican)\n"
	"static float3 g_romPunt = float3(0.0f, 0.0f, 0.0f);\n"
	"float3 RomLuces(float3 pMundo, float3 nv)\n"
	"{\n"
	"	float3 s = 0;\n"
	"	for(int i = 0; i < 12; ++i)\n"
	"	{\n"
	"		float3 L = g_romPL[i].xyz - pMundo;\n"
	"		float d = length(L) + 0.001f;\n"
	"		float a = saturate(1.0f - d * g_romPL[i].w);\n"
	"		float3 Lv = mul(float4(L / d, 0.0f), g_romVista);\n"
	"		s += g_romPC[i].xyz * (a * a * saturate(dot(nv, Lv) * 0.8f + 0.2f));\n"
	"	}\n"
	"	return s;\n"
	"}\n"
	"// Para el terreno, que no trae su normal al pixel: se toma el suelo como horizontal.\n"
	"float3 RomLucesSuelo(float3 pMundo, float3 n)\n"
	"{\n"
	"	float3 s = 0;\n"
	"	for(int i = 0; i < 12; ++i)\n"
	"	{\n"
	"		float3 L = g_romPL[i].xyz - pMundo;\n"
	"		float d = length(L) + 0.001f;\n"
	"		float a = saturate(1.0f - d * g_romPL[i].w);\n"
	"		s += g_romPC[i].xyz * (a * a * saturate(dot(n, L / d) * 0.7f + 0.3f));\n"
	"	}\n"
	"	return s;\n"
	"}\n"
	"// Devuelve cuanta luz del sol llega: 1 = toda, (1 - fuerza) = tapado.\n"
	"float RomSombra(float3 pMundo, float ndl)\n"
	"{\n"
	"	float4 p = mul(float4(pMundo, 1.0f), g_romSM);\n"
	"	float2 uv = p.xy * float2(0.5f, -0.5f) + 0.5f;\n"
	"	float z = p.z - g_romSP.y;\n"
	"	float s = 0.0f;\n"
	"	float tx = max(g_romSP.x, 0.00002f);\n"
	"	float2 tq = uv / tx - 0.5f;\n"
	"	float2 fq = frac(tq);\n"
	"	float2 bq = (floor(tq) + 0.5f) * tx;\n"
	"	for(int y = -1; y <= 2; ++y)\n"
	"	{\n"
	"		float wy = saturate(y + 2.0f - fq.y) * saturate(2.0f - y + fq.y);\n"
	"		for(int x = -1; x <= 2; ++x)\n"
	"		{\n"
	"			float wx = saturate(x + 2.0f - fq.x) * saturate(2.0f - x + fq.x);\n"
	"			float d = tex2Dlod(texRomSombra, float4(bq + float2(x, y) * tx, 0, 0)).r;\n"
	"			s += ((d < z) ? 1.0f : 0.0f) * wx * wy;\n"
	"		}\n"
	"	}\n"
	"	s /= 9.0f;\n"
	"	float2 b = abs(p.xy);\n"
	"	float borde = saturate((1.0f - max(b.x, b.y)) * 8.0f);\n"
	"	float cara = saturate(ndl * 3.0f + 0.5f);\n"
	"	return saturate(1.0f - saturate(s) * borde * cara * g_romSP.z * g_romSP.w);\n"
	"}\n"
	"void RomLuz(inout float4 dif, inout float4 spec, float4 nObj, float4 nVista, float4 pVista, float3 lVista, float3 solVista, float2 alto)\n"
	"{\n"
	"	float3 n = normalize(nObj.xyz);\n"
	"	float4 c = g_romLuz[0] + g_romLuz[1];\n"
	"	c += g_romLuz[2] * n.x;\n"
	"	c += g_romLuz[3] * n.y;\n"
	"	c += g_romLuz[4] * n.z;\n"
	"	c += g_romLuz[5] * (n.x * n.z);\n"
	"	c += g_romLuz[6] * (n.z * n.y);\n"
	"	c += g_romLuz[7] * (n.y * n.x);\n"
	"	c += g_romLuz[8] * (3 * n.z * n.z - 1);\n"
	"	c += g_romLuz[9] * (n.x * n.x - n.y * n.y);\n"
	"	float3 nGeo = normalize(nVista.xyz);\n"
	"	float3 nv = RomRelieve(nGeo, pVista.xyz, alto);\n"
	"	float3 sv = solVista / max(length(solVista), 0.001f);\n"
	"	c.xyz *= 1.0f - 0.92f * g_romNoche.w;\n"
	"	c.xyz *= saturate(1.0f + (dot(nv, sv) - dot(nGeo, sv)) * 1.5f);\n"
	"	float3 pMundo = float3(nObj.w, nVista.w, pVista.w);\n"
	"	float3 puntuales = RomLuces(pMundo, nv);\n"
	"	c.xyz = lerp(c.xyz, g_romLuz[13].xyz, g_romLuz[13].w);\n"
	"	c.xyz += puntuales;\n"		// despues de la luz propia: antes la borraba en paredes y suelos de mazmorras (solo se alumbraban los personajes)
	"	g_romPunt = puntuales;\n"
	"	c.w = 1;\n"
	"	dif = saturate(c * dif);\n"
	"	float3 V = normalize(-pVista.xyz);\n"
	"	float3 L = normalize(lVista);\n"
	"	float3 H = normalize(V + L);\n"
	"	float NL = saturate(dot(nv, L) * 4.0f);\n"
	"	float HN = saturate(dot(H, nv));\n"
	"	spec.xyz = saturate(g_romLuz[12].xyz * (pow(HN, 16) * NL * 3.0f));\n"
	"	spec.w = 1;\n"
	"	float sol = RomSombra(pMundo, dot(nGeo, sv));\n"
	"	sol = lerp(sol, 1.0f, g_romLuz[13].w);\n"
	"	dif.xyz *= sol;\n"
	"	spec.xyz *= sol * sol;\n"
	"	// S6: nieve sobre lo que mira hacia arriba (se mezcla al final del pixel) y mojado\n"
	"	float3 arribaV = normalize(mul(float4(0.0f, 1.0f, 0.0f, 0.0f), g_romVista));\n"
	"	float arriba = dot(nGeo, arribaV);\n"
	"	float expuesto = 1.0f - g_romLuz[13].w;\n"
	"	g_romNieveK = saturate(arriba * 2.5f - 0.6f) * g_romClima.x * expuesto;\n"
	"	g_romNieveColor = float3(0.86f, 0.90f, 1.0f) * saturate(c.xyz) * sol;\n"
	"	float moj = g_romClima.y * saturate(arriba * 0.5f + 0.7f) * expuesto;\n"
	"	dif.xyz *= 1.0f - 0.30f * moj;\n"
	"	spec.xyz = saturate(spec.xyz * (1.0f + 2.0f * moj));\n"
	"	// C2: charcos en lo llano, por manchas que crecen mientras mas mojado esta\n"
	"	float charco = saturate((RomRuido(pMundo.xz * 0.035f) * 0.65f + RomRuido(pMundo.xz * 0.11f + 3.0f) * 0.35f - (0.80f - 0.40f * g_romClima.y)) * 9.0f) * saturate(arriba * 14.0f - 13.0f) * saturate(g_romClima.y * 4.0f) * expuesto * (1.0f - g_romNieveK);\n"
	"	float fres = pow(1.0f - saturate(dot(nGeo, V)), 3.0f);\n"
	"	dif.xyz = lerp(dif.xyz, dif.xyz * 0.45f + saturate(c.xyz) * float3(0.50f, 0.58f, 0.70f) * (0.10f + 0.55f * fres), charco);\n"
	"	spec.xyz = saturate(spec.xyz + g_romLuz[12].xyz * (pow(saturate(dot(H, nGeo)), 120.0f) * sol * charco * 2.0f));\n"
	"	if(g_romDep.x > 5.5f) { dif.xyz = puntuales; spec.xyz = 0; }\n"
	"	else if(g_romDep.x > 2.5f)\n"
	"	{\n"
	"		// vistas de prueba del mapa: 3 = donde cae en el mapa, 4 = distancia guardada, 5 = distancia propia\n"
	"		float4 q = mul(float4(pMundo, 1.0f), g_romSM);\n"
	"		float2 quv = q.xy * float2(0.5f, -0.5f) + 0.5f;\n"
	"		float qd = tex2Dlod(texRomSombra, float4(quv, 0, 0)).r;\n"
	"		spec.xyz = 0;\n"
	"		if(g_romDep.x > 4.5f) dif.xyz = q.z;\n"
	"		else if(g_romDep.x > 3.5f) dif.xyz = qd;\n"
	"		else dif.xyz = float3(quv.x, quv.y, 0);\n"
	"	}\n"
	"	else if(g_romDep.x > 1.5f) { dif.xyz = sol; spec.xyz = 0; }\n"
	"	else if(g_romDep.x > 0.5f) { dif.xyz = n * 0.5f + 0.5f; spec.xyz = 0; }\n"
	"}\n";
}

// Pixel del mapa de sombras: recorta por la transparencia de la textura (hojas, rejas) y escribe la distancia al sol.
inline IDirect3DPixelShader9 *RomLuz_PSSombra()
{
	static IDirect3DPixelShader9 *s_ps = NULL;
	static BOOL s_intentado = FALSE;
	if(s_intentado == FALSE)
	{
		s_intentado = TRUE;
		const char *fuente =
			"sampler2D texDiffuse : register(s0);\n"
			"float4 g_romS : register(c8);\n"		// x = umbral de transparencia (2 = no proyecta nada)
			"float4 main(float2 uv : TEXCOORD0, float3 d : TEXCOORD7) : COLOR\n"
			"{\n"
			"	float a = tex2D(texDiffuse, uv).a;\n"
			"	clip(a - g_romS.x);\n"
			"	float z = d.x / d.z;\n"
			"	if(g_romS.y > 0.5f) z = 0.25f;\n"
			"	return float4(z, z, z, 1.0f);\n"
			"}\n";
		LPD3DXBUFFER codigo = NULL;
		LPD3DXBUFFER errores = NULL;
		if(D3DXCompileShader(fuente, (UINT) strlen(fuente), NULL, NULL, "main", "ps_3_0", 0, &codigo, &errores, NULL) == D3D_OK && codigo)
		{
			g_ruEngineD3D->GetD3DDevice()->CreatePixelShader((DWORD *) codigo->GetBufferPointer(), &s_ps);
		}
		else
		{
			RomLuz_Log("mapa de sombras", errores ? (const char *) errores->GetBufferPointer() : "pixel: no compilo");
		}
		if(codigo) codigo->Release();
		if(errores) errores->Release();
	}
	return s_ps;
}

inline IDirect3DVertexShader9 *RomLuz_CompilaVS(const char *nombre, const std::string &fuente)
{
	LPD3DXBUFFER codigo = NULL;
	LPD3DXBUFFER errores = NULL;
	IDirect3DVertexShader9 *vs = NULL;
	if(D3DXCompileShader(fuente.c_str(), (UINT) fuente.size(), NULL, NULL, "main", "vs_3_0", 0, &codigo, &errores, NULL) == D3D_OK && codigo)
	{
		g_ruEngineD3D->GetD3DDevice()->CreateVertexShader((DWORD *) codigo->GetBufferPointer(), &vs);
	}
	else
	{
		RomLuz_Log(nombre, errores ? (const char *) errores->GetBufferPointer() : "vertice: no compilo");
	}
	if(codigo) codigo->Release();
	if(errores) errores->Release();
	return vs;
}

inline BOOL RomLuz_Compilar(const char *nombre, const char *vsFuente, const char *psFuente, IDirect3DVertexShader9 **vsSalida, IDirect3DPixelShader9 **psSalida, IDirect3DVertexShader9 **vsSombraSalida)
{
	*vsSalida = NULL;
	*psSalida = NULL;
	*vsSombraSalida = NULL;

	std::string ps = std::string(RomLuz_FuentePS()) + psFuente;

	IDirect3DVertexShader9 *vsNuevo = RomLuz_CompilaVS(nombre, std::string(RomLuz_FuenteVS()) + vsFuente);
	IDirect3DVertexShader9 *vsSombra = RomLuz_CompilaVS(nombre, std::string("#define ROM_SOMBRA 1\n") + RomLuz_FuenteVS() + vsFuente);
	IDirect3DPixelShader9 *psNuevo = NULL;

	LPD3DXBUFFER codigo = NULL;
	LPD3DXBUFFER errores = NULL;
	if(D3DXCompileShader(ps.c_str(), (UINT) ps.size(), NULL, NULL, "main", "ps_3_0", 0, &codigo, &errores, NULL) == D3D_OK && codigo)
	{
		g_ruEngineD3D->GetD3DDevice()->CreatePixelShader((DWORD *) codigo->GetBufferPointer(), &psNuevo);
	}
	else
	{
		RomLuz_Log(nombre, errores ? (const char *) errores->GetBufferPointer() : "pixel: no compilo");
	}
	if(codigo) codigo->Release();
	if(errores) errores->Release();

	if(vsNuevo && psNuevo && vsSombra && RomLuz_PSSombra())
	{
		*vsSalida = vsNuevo;
		*psSalida = psNuevo;
		*vsSombraSalida = vsSombra;
		++g_romSombra.sombreadores;
		RomLuz_Log(nombre, "luz por pixel y sombra listas");
		return TRUE;
	}

	// Un modelo 3 solo vale en pareja: si falta uno, no se usa ninguno.
	if(vsNuevo) vsNuevo->Release();
	if(psNuevo) psNuevo->Release();
	if(vsSombra) vsSombra->Release();
	++g_romSombra.fallas;
	RomLuz_Log(nombre, "sin luz por pixel: se queda el sombreador original");
	return FALSE;
}

// Lee el ajuste dos veces por segundo. Si el ajuste no existe, encendido.
inline BOOL RomLuz_Activa()
{
	static DWORD s_leido = 0;
	static BOOL s_activa = TRUE;
	DWORD ahora = GetTickCount();
	if(s_leido == 0 || ahora - s_leido > 500)
	{
		RuPropertyType valor;
		s_leido = ahora ? ahora : 1;
		s_activa = TRUE;
		if(g_ruEngineSettings && g_ruEngineSettings->GetSetting("pixellight:enable", valor))
		{
			s_activa = boost::get<INT32>(valor) != 0;
		}
	}
	return s_activa;
}

// Se llama en BeginPass, despues de mandar las constantes del vertice. constantesVS = m_shaderConstants.
// umbral: transparencia a partir de la cual el material tapa la luz (0 = todo tapa, 2 = no proyecta sombra).
// ---- Terreno: solo recibe la sombra del sol (su luz sigue por vertice). El mapa va en el muestreador 9. ----
#define ROM_LUZ_MUESTRA_TERRENO	9

inline IDirect3DPixelShader9 *RomLuz_CompilaPS(const char *nombre, const std::string &fuente)
{
	LPD3DXBUFFER codigo = NULL;
	LPD3DXBUFFER errores = NULL;
	IDirect3DPixelShader9 *ps = NULL;
	if(D3DXCompileShader(fuente.c_str(), (UINT) fuente.size(), NULL, NULL, "main", "ps_3_0", 0, &codigo, &errores, NULL) == D3D_OK && codigo)
	{
		g_ruEngineD3D->GetD3DDevice()->CreatePixelShader((DWORD *) codigo->GetBufferPointer(), &ps);
	}
	else
	{
		RomLuz_Log(nombre, errores ? (const char *) errores->GetBufferPointer() : "pixel: no compilo");
	}
	if(codigo) codigo->Release();
	if(errores) errores->Release();
	return ps;
}

inline void RomLuz_CompilarTerreno(const char *vsFuente, const char *psFuente1, const char *psFuente2, IDirect3DVertexShader9 **vsSalida, IDirect3DPixelShader9 **psSalida1, IDirect3DPixelShader9 **psSalida2)
{
	std::string pre = std::string("#define ROM_MAPA_S s9\n") + RomLuz_FuentePS();
	IDirect3DVertexShader9 *vs = RomLuz_CompilaVS("terreno", std::string("#define ROM_PIXEL 1\nfloat4 g_romSolMundo : register(c24);\n") + vsFuente);
	IDirect3DPixelShader9 *ps1 = RomLuz_CompilaPS("terreno", pre + psFuente1);
	IDirect3DPixelShader9 *ps2 = RomLuz_CompilaPS("terreno", pre + psFuente2);
	if(vs && ps1 && ps2)
	{
		*vsSalida = vs;
		*psSalida1 = ps1;
		*psSalida2 = ps2;
		RomLuz_Log("terreno", "sombra del sol lista");
		return;
	}
	if(vs) vs->Release();
	if(ps1) ps1->Release();
	if(ps2) ps2->Release();
	*vsSalida = NULL;
	*psSalida1 = NULL;
	*psSalida2 = NULL;
	RomLuz_Log("terreno", "sin sombra del sol: se queda el sombreador original");
}

// Se llama en BeginPass del terreno, despues de poner sus sombreadores y constantes. Solo actua si este cuadro hay mapa.
inline void RomLuz_UsarTerreno(CRuEngineD3D *engine, IDirect3DVertexShader9 *vs, IDirect3DPixelShader9 *ps, REAL *constantesVS)
{
	BOOL hayMapa = (g_romSombra.lista && g_romSombra.mapa) ? TRUE : FALSE;
	if(g_romSombra.enPasada || vs == NULL || ps == NULL || (hayMapa == FALSE && g_romLuces.n == 0 && g_romClima.px[0] <= 0.0f && g_romClima.px[1] <= 0.0f && g_romSombra.variacion <= 0.0f) || RomLuz_Activa() == FALSE)
	{
		return;
	}
	constantesVS[24 * 4 + 0] = g_romSombra.sol[0];
	constantesVS[24 * 4 + 1] = g_romSombra.sol[1];
	constantesVS[24 * 4 + 2] = g_romSombra.sol[2];
	constantesVS[24 * 4 + 3] = g_romSombra.sol[3];
	engine->SetVertexShaderConstants(24, &constantesVS[24 * 4], 1);
	engine->SetVertexShader(vs);
	engine->SetPixelShader(ps);
	REAL p[8] = { 1.0f / (REAL) (g_romSombra.tam > 0 ? g_romSombra.tam : 2048), g_romSombra.sesgo, g_romSombra.fuerza, hayMapa ? 1.0f : 0.0f, (REAL) g_romSombra.depura, g_romSombra.relieve, g_romSombra.variacion, 0.0f };
	engine->SetPixelShaderConstants(25, g_romSombra.matriz, 4);
	engine->SetPixelShaderConstants(29, p, 2);
	engine->SetPixelShaderConstants(31, g_romSombra.sol, 1);		// S4: hacia el sol, en el mundo (w = 1 si hay sol)
	engine->SetPixelShaderConstants(54, g_romLuces.pos, ROM_LUCES_MAX);
	engine->SetPixelShaderConstants(66, g_romLuces.col, ROM_LUCES_MAX);
	engine->SetPixelShaderConstants(51, g_romClima.px, 2);		// S6
	{ float k = RomOscuridad() * (g_romInterior ? 0.0f : 1.0f); float u = 1.0f - 0.35f * g_romClima.nublado; float nn[4] = { (1.0f - 0.95f * k) * u, (1.0f - 0.92f * k) * u, (1.0f - 0.80f * k) * u, k }; engine->SetPixelShaderConstants(53, nn, 1); }	// C2: el suelo no sigue las luces del ambiente
	if(hayMapa == FALSE) return;
	((IRuBaseTexture *) g_romSombra.mapa)->Select(ROM_LUZ_MUESTRA_TERRENO);
	engine->SetSamplerState(ROM_LUZ_MUESTRA_TERRENO, D3DSAMP_MINFILTER, D3DTEXF_POINT);
	engine->SetSamplerState(ROM_LUZ_MUESTRA_TERRENO, D3DSAMP_MAGFILTER, D3DTEXF_POINT);
	engine->SetSamplerState(ROM_LUZ_MUESTRA_TERRENO, D3DSAMP_MIPFILTER, D3DTEXF_NONE);
	engine->SetSamplerState(ROM_LUZ_MUESTRA_TERRENO, D3DSAMP_ADDRESSU, D3DTADDRESS_CLAMP);
	engine->SetSamplerState(ROM_LUZ_MUESTRA_TERRENO, D3DSAMP_ADDRESSV, D3DTADDRESS_CLAMP);
}

inline BOOL RomLuz_Usar(CRuEngineD3D *engine, IDirect3DVertexShader9 *vs, IDirect3DPixelShader9 *ps, IDirect3DVertexShader9 *vsSombra, REAL *constantesVS, REAL umbral)
{
	if(g_romSombra.enPasada)
	{
		// Mapa de sombras: solo llega aqui lo que RomSombra_Proyecta dejo pasar
		if(vsSombra == NULL) return FALSE;
		REAL k[4] = { umbral, 0.0f, 0.0f, 0.0f };
		// La posicion en el mapa la calcula el sombreador con esta matriz (mundo -> mapa), no con la camara del motor
		engine->SetVertexShaderConstants(20, &g_romSombra.matriz[0], 1);
		engine->SetVertexShaderConstants(24, &g_romSombra.matriz[4], 1);
		engine->SetVertexShaderConstants(31, &g_romSombra.matriz[8], 1);
		engine->SetVertexShader(vsSombra);
		engine->SetPixelShader(RomLuz_PSSombra());
		engine->SetPixelShaderConstants(ROM_LUZ_REGISTRO_PS, k, 1);
		engine->SetRenderState(D3DRS_ALPHABLENDENABLE, FALSE);
		engine->SetRenderState(D3DRS_ALPHATESTENABLE, FALSE);
		engine->SetRenderState(D3DRS_ZENABLE, TRUE);
		engine->SetRenderState(D3DRS_ZWRITEENABLE, TRUE);
		engine->SetRenderState(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		engine->SetRenderState(D3DRS_CULLMODE, D3DCULL_NONE);
		engine->SetRenderState(D3DRS_COLORWRITEENABLE, 0x0000000F);
		return TRUE;
	}

	if(vs == NULL || ps == NULL || RomLuz_Activa() == FALSE)
	{
		return FALSE;
	}

	// El sol va en el registro c24 del vertice (reservado en el motor) y con la copia llega tambien al pixel
	constantesVS[24 * 4 + 0] = g_romSombra.sol[0];
	constantesVS[24 * 4 + 1] = g_romSombra.sol[1];
	constantesVS[24 * 4 + 2] = g_romSombra.sol[2];
	constantesVS[24 * 4 + 3] = g_romSombra.sol[3];
	engine->SetVertexShaderConstants(24, &constantesVS[24 * 4], 1);

	engine->SetVertexShader(vs);
	engine->SetPixelShader(ps);
	// etapa 2: la luz propia de paredes y suelos ("luz propia = 1") se salta toda la iluminacion; en la noche y en las cuevas se baja, salvo en las fuentes de luz
	REAL luzLocal[ROM_LUZ_NUM_REGISTROS * 4];
	memcpy(luzLocal, &constantesVS[10 * 4], sizeof(luzLocal));
	{ float kd = RomOscuridad(); if(g_romDimSI > 0.0f && kd > 0.0f) luzLocal[13 * 4 + 3] *= 1.0f - 0.95f * kd; }
	engine->SetPixelShaderConstants(ROM_LUZ_REGISTRO_PS, luzLocal, ROM_LUZ_NUM_REGISTROS);

	REAL p[8] = { 0.0f, 0.0f, 0.0f, 0.0f, (REAL) g_romSombra.depura, g_romSombra.relieve, 0.0f, 0.0f };
	if(g_romSombra.lista && g_romSombra.mapa)
	{
		p[0] = 1.0f / (REAL) g_romSombra.tam;
		p[1] = g_romSombra.sesgo;
		p[2] = g_romSombra.fuerza;
		p[3] = 1.0f;
		engine->SetPixelShaderConstants(25, g_romSombra.matriz, 4);
		((IRuBaseTexture *) g_romSombra.mapa)->Select(ROM_LUZ_MUESTRA_SOMBRA);
		engine->SetSamplerState(ROM_LUZ_MUESTRA_SOMBRA, D3DSAMP_MINFILTER, D3DTEXF_POINT);
		engine->SetSamplerState(ROM_LUZ_MUESTRA_SOMBRA, D3DSAMP_MAGFILTER, D3DTEXF_POINT);
		engine->SetSamplerState(ROM_LUZ_MUESTRA_SOMBRA, D3DSAMP_MIPFILTER, D3DTEXF_NONE);
		engine->SetSamplerState(ROM_LUZ_MUESTRA_SOMBRA, D3DSAMP_ADDRESSU, D3DTADDRESS_CLAMP);
		engine->SetSamplerState(ROM_LUZ_MUESTRA_SOMBRA, D3DSAMP_ADDRESSV, D3DTADDRESS_CLAMP);
	}
	engine->SetPixelShaderConstants(29, p, 2);
	// S3: fuentes de luz del cuadro y la matriz de vista (c3 a c5 del vertice) para llevar su direccion a la vista
	engine->SetPixelShaderConstants(54, g_romLuces.pos, ROM_LUCES_MAX);
	engine->SetPixelShaderConstants(66, g_romLuces.col, ROM_LUCES_MAX);
	engine->SetPixelShaderConstants(48, &constantesVS[3 * 4], 3);
	engine->SetPixelShaderConstants(51, g_romClima.px, 2);		// S6
	{ float k = RomOscuridad() * (g_romInterior ? 0.0f : 1.0f); float u = 1.0f - 0.35f * g_romClima.nublado; float nn[4] = { (1.0f - 0.95f * k) * u, (1.0f - 0.92f * k) * u, g_romVentana, g_romEmisor ? 0.0f : g_romCuevaK }; engine->SetPixelShaderConstants(53, nn, 1); }	// C2: el suelo no sigue las luces del ambiente
	return TRUE;
}

#pragma managed(pop)
