#pragma once
// Runes Of Mods (23 dic 2026): que no nieve ni se moje bajo techo.
// Malla de 48 x 48 celdas de 10 unidades alrededor de la camara; cada celda guarda la altura de lo mas alto que hay ahi
// (tejado, puente o suelo), medida con un rayo hacia abajo. La malla sube a una textura (RomTecho_Pon, en RuEngineD3D.cpp)
// y cada punto del mundo se compara con ella en el pixel (RomTecho, en RomLuz.h).
// La idea de medir el techo con rayos y guardarlo por celdas sale del clima de Drikkel (RuMapWeather.h).
#include "RuEntityOptimalTerrain.h"
#include "../../Renderer/RendererNode/RomSombra.h"
#include <algorithm>
#include <math.h>

inline void RomTecho_Actualiza(CRuOptimalTerrain *terreno, const CRuVector3 &c)
{
	enum { N = ROM_TECHO_LADO, NN = N * N };
	struct Paso { int x, z; };
	static Paso s_orden[NN];
	static int s_x[NN], s_z[NN], s_turno = 0;
	static CRuOptimalTerrain *s_terreno = NULL;
	static float s_antesX = 0.0f, s_antesZ = 0.0f;
	static bool s_listo = false;

	g_romTecho.activo = 0;
	if (terreno == NULL) { s_terreno = NULL; return; }
	if (g_romClima.px[0] <= 0.0f && g_romClima.px[1] <= 0.0f && g_romClima.lluvia <= 0.0f && g_romClima.nieve <= 0.0f) return;

	if (!s_listo)
	{
		s_listo = true;
		int n = 0;
		for (int z = 0; z < N; ++z) for (int x = 0; x < N; ++x) { s_orden[n].x = x - N / 2; s_orden[n].z = z - N / 2; ++n; }
		std::sort(s_orden, s_orden + NN, [](const Paso &a, const Paso &b) { return a.x * a.x + a.z * a.z < b.x * b.x + b.z * b.z; });
	}
	// Otra zona o un salto largo: lo medido ya no vale
	if (terreno != s_terreno || fabsf(c.x - s_antesX) > 300.0f || fabsf(c.z - s_antesZ) > 300.0f)
	{
		for (int i = 0; i < NN; ++i) { s_x[i] = s_z[i] = 0x7FFFFFFF; g_romTecho.altura[i] = ROM_TECHO_NADA; }
		s_terreno = terreno;
		s_turno = 0;
		++g_romTecho.version;
	}
	s_antesX = c.x; s_antesZ = c.z;

	const int cx = (int) floorf(c.x / ROM_TECHO_CELDA), cz = (int) floorf(c.z / ROM_TECHO_CELDA);
	CRuMatrix4x4 identidad;
	auto mide = [&](const Paso &p)
	{
		int x = cx + p.x, z = cz + p.z;
		int i = (((x % N) + N) % N) + (((z % N) + N) % N) * N;
		CRuCollisionQuery_Segment_Nearest q;
		q.m_worldTransform = &identidad;
		q.m_invWorldTransform = &identidad;
		q.m_ignoreBackface = FALSE;
		q.m_exclusionMask = RuWorld::ruTRIFLAGS_EXTENTMARKER | RuWorld::ruTRIFLAGS_FOLIAGE;
		float px = (x + 0.5f) * ROM_TECHO_CELDA, pz = (z + 0.5f) * ROM_TECHO_CELDA;
		q.m_colSegment.SetFromPoints(CRuVector3(px, c.y + 800.0f, pz), CRuVector3(px, c.y - 1200.0f, pz));
		terreno->QueryCollision(&q);
		g_romTecho.altura[i] = q.m_positiveHit ? q.m_collisionPoint.y : ROM_TECHO_NADA;
		s_x[i] = x; s_z[i] = z;
		++g_romTecho.version;
	};
	int quedan = 28;
	for (int n = 0; n < NN && quedan > 0; ++n)
	{
		int x = cx + s_orden[n].x, z = cz + s_orden[n].z;
		int i = (((x % N) + N) % N) + (((z % N) + N) % N) * N;
		if (s_x[i] == x && s_z[i] == z) continue;
		mide(s_orden[n]);
		--quedan;
	}
	// Con todo medido se repasan 2 por cuadro: los edificios pueden terminar de cargar despues
	for (int n = 0; n < 2 && quedan > 0; ++n, --quedan) { mide(s_orden[s_turno]); s_turno = (s_turno + 1) % NN; }
	// ROMTECHO2: la malla gruesa, por tiempo: hasta 1.5 ms por cuadro mientras falte algo por medir y 0.2 ms de repaso
	{
		enum { M = ROM_TECHO2_LADO, MM = M * M };
		static Paso s_orden2[MM];
		static int s_x2[MM], s_z2[MM], s_turno2 = 0, s_desde = 0, s_cx2 = 0x7FFFFFFF, s_cz2 = 0;
		static bool s_listo2 = false;
		static CRuOptimalTerrain *s_terreno2 = NULL;
		if (!s_listo2)
		{
			s_listo2 = true;
			int n = 0;
			for (int z = 0; z < M; ++z) for (int x = 0; x < M; ++x) { s_orden2[n].x = x - M / 2; s_orden2[n].z = z - M / 2; ++n; }
			std::sort(s_orden2, s_orden2 + MM, [](const Paso &a, const Paso &b) { return a.x * a.x + a.z * a.z < b.x * b.x + b.z * b.z; });
		}
		const int cx2 = (int) floorf(c.x / ROM_TECHO2_CELDA), cz2 = (int) floorf(c.z / ROM_TECHO2_CELDA);
		if (terreno != s_terreno2 || s_cx2 == 0x7FFFFFFF || abs(cx2 - s_cx2) >= M || abs(cz2 - s_cz2) >= M)
		{
			for (int i = 0; i < MM; ++i) { s_x2[i] = s_z2[i] = 0x7FFFFFFF; g_romTecho.lejos[i] = ROM_TECHO_NADA; }
			s_terreno2 = terreno;
			s_turno2 = 0;
			s_cx2 = 0x7FFFFFFF;
		}
		if (cx2 != s_cx2 || cz2 != s_cz2) { s_cx2 = cx2; s_cz2 = cz2; s_desde = 0; }
		auto mide2 = [&](const Paso &p, bool siempre) -> bool
		{
			int x = cx2 + p.x, z = cz2 + p.z;
			int i = (((x % M) + M) % M) + (((z % M) + M) % M) * M;
			if (!siempre && s_x2[i] == x && s_z2[i] == z) return false;
			CRuCollisionQuery_Segment_Nearest q;
			q.m_worldTransform = &identidad;
			q.m_invWorldTransform = &identidad;
			q.m_ignoreBackface = FALSE;
			q.m_exclusionMask = RuWorld::ruTRIFLAGS_EXTENTMARKER | RuWorld::ruTRIFLAGS_FOLIAGE;
			float px = (x + 0.5f) * ROM_TECHO2_CELDA, pz = (z + 0.5f) * ROM_TECHO2_CELDA;
			q.m_colSegment.SetFromPoints(CRuVector3(px, c.y + 1200.0f, pz), CRuVector3(px, c.y - 1600.0f, pz));
			terreno->QueryCollision(&q);
			g_romTecho.lejos[i] = q.m_positiveHit ? q.m_collisionPoint.y : ROM_TECHO_NADA;
			s_x2[i] = x; s_z2[i] = z;
			++g_romTecho.version;
			return true;
		};
		LARGE_INTEGER fr, t0, t1;
		QueryPerformanceFrequency(&fr);
		QueryPerformanceCounter(&t0);
		const bool falta = s_desde < MM;
		const double tope = (falta ? 0.0015 : 0.0002) * (double) fr.QuadPart;
		for (int n = 0; n < 400; ++n)
		{
			if (falta)
			{
				while (s_desde < MM && !mide2(s_orden2[s_desde], false)) ++s_desde;
				if (s_desde >= MM) break;
				++s_desde;
			}
			else { mide2(s_orden2[s_turno2], true); s_turno2 = (s_turno2 + 1) % MM; }
			QueryPerformanceCounter(&t1);
			if ((double) (t1.QuadPart - t0.QuadPart) > tope) break;
		}
	}
	g_romTecho.activo = 1;

	// Diagnostico: con la variable de ambiente ROM_TECHO_LOG, cada 5 s anota todo lo que cruza la columna de la camara
	static int s_log = -1;
	static DWORD s_antesLog = 0;
	if (s_log < 0) { char v[8] = { 0 }; s_log = GetEnvironmentVariableA("ROM_TECHO_LOG", v, sizeof(v)) > 0 ? 1 : 0; }
	if (s_log && GetTickCount() - s_antesLog > 5000)
	{
		s_antesLog = GetTickCount();
		FILE *f = fopen("rom_techo.log", "a");
		if (f)
		{
			fprintf(f, "camara %.0f %.0f %.0f\n", c.x, c.y, c.z);
			for (int lado = 0; lado < 2; ++lado)
			{
				float alto = c.y + 3000.0f;
				for (int n = 0; n < 14; ++n)
				{
					CRuCollisionQuery_Segment_Nearest q;
					q.m_worldTransform = &identidad; q.m_invWorldTransform = &identidad;
					q.m_ignoreBackface = lado ? TRUE : FALSE;
					q.m_exclusionMask = 0;
					q.m_colSegment.SetFromPoints(CRuVector3(c.x, alto, c.z), CRuVector3(c.x, c.y - 1200.0f, c.z));
					terreno->QueryCollision(&q);
					if (!q.m_positiveHit) break;
					fprintf(f, "  %s y %+.0f marca %08X\n", lado ? "solo de frente" : "todas", q.m_collisionPoint.y - c.y, (unsigned) q.m_collisionFlag);
					alto = q.m_collisionPoint.y - 0.5f;
				}
			}
			fclose(f);
		}
	}
}
