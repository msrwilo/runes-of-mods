// Runes Of Mods B3 (2 dic 2026): medidor de tirones y ajustes contra tirones. Ver RomPerf.h.
#include <windows.h>
#include <stdio.h>
#include <string.h>

#include <dbghelp.h>
#pragma comment(lib, "dbghelp.lib")
#include <mmsystem.h>
#pragma comment(lib, "winmm.lib")
#include <map>
#include <set>
#include <string>
#include <vector>
#include <algorithm>

#include "RomPerf.h"

static void RomPerfil_Empieza();
static void RomPerfil_Termina(int etiqueta);
static void Hora(char *texto);

// ---------------------------------------------------------------------------------------------
// Ajustes contra tirones
// ---------------------------------------------------------------------------------------------
static volatile LONG s_cacheSeg = 20;		// original del motor: 20 s
static volatile LONG s_precarga = 0;
static volatile LONG s_bufer = 0;

static bool IniPath(char *ruta)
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

static int IniKey(const char *clave, int porDefecto)
{
	char ruta[MAX_PATH];
	if(!IniPath(ruta))
		return porDefecto;
	return (int) GetPrivateProfileIntA("runes of mods", clave, porDefecto, ruta);
}

static void IniSet(const char *clave, int valor)
{
	char ruta[MAX_PATH], texto[32];
	if(!IniPath(ruta))
		return;
	sprintf(texto, "%d", valor);
	WritePrivateProfileStringA("runes of mods", clave, texto, ruta);
}

static int ClampCache(int seg)
{
	if(seg < 20)
		return 20;
	if(seg > 900)
		return 900;	// el motor usa 1,000,000 ms como "tirar ya"
	return seg;
}

static int s_buferArranque = 0;
static bool s_ajustesLeidos = false;
static void LeeAjustes()
{
	if(s_ajustesLeidos)
		return;
	s_ajustesLeidos = true;
	s_cacheSeg = ClampCache(IniKey("effect cache seconds", 20));
	s_precarga = IniKey("effect preload", 0) ? 1 : 0;
	s_bufer = IniKey("dynamic buffers in memory", 1) ? 1 : 0;
	s_buferArranque = s_bufer;
}

// Apagado: en las mediciones del 2 dic 2026 el motor nunca relleno un bufer fijo ("cambiados 0"),
// asi que el cambio de bufer no arregla nada. El codigo queda dormido en RuEngine_InstanceManager.cpp.
int RomPerf_BufferRename()
{
	return 0;
}

// Vale lo que decia el archivo al arrancar: los buferes se crean una vez y se reutilizan.
int RomPerf_DynManaged()
{
	LeeAjustes();
	return (int) s_buferArranque;
}

int RomPerf_Get(const char *nombre)
{
	LeeAjustes();
	if(nombre == NULL)
		return 0;
	if(strcmp(nombre, "cache") == 0)
		return (int) s_cacheSeg;
	if(strcmp(nombre, "precarga") == 0)
		return (int) s_precarga;
	if(strcmp(nombre, "bufer") == 0)
		return (int) s_bufer;
	if(strcmp(nombre, "medidor") == 0)
		return RomPerf_On();
	return 0;
}

void RomPerf_Set(const char *nombre, int valor)
{
	LeeAjustes();
	if(nombre == NULL)
		return;
	if(strcmp(nombre, "cache") == 0)
	{
		s_cacheSeg = ClampCache(valor);
		IniSet("effect cache seconds", (int) s_cacheSeg);
	}
	else if(strcmp(nombre, "precarga") == 0)
	{
		s_precarga = valor ? 1 : 0;
		IniSet("effect preload", (int) s_precarga);
	}
	else if(strcmp(nombre, "bufer") == 0)
	{
		s_bufer = valor ? 1 : 0;
		IniSet("dynamic buffers in memory", (int) s_bufer);
	}
	else if(strcmp(nombre, "perfil") == 0)
	{
		// valor > 0: empieza; 0 o negativo: termina y escribe rom_perfil.txt (la etiqueta es el numero)
		if(valor > 0)
			RomPerfil_Empieza();
		else
			RomPerfil_Termina(-valor);
	}
}

int RomPerf_CacheMs()
{
	LeeAjustes();
	return (int) s_cacheSeg * 1000;
}

// ---------------------------------------------------------------------------------------------
// Medidor
// ---------------------------------------------------------------------------------------------
static const char *SECCIONES[8] = { "", "logica", "agenda", "envio", "interfaz", "dibujo", "present", "resto" };

struct Evento
{
	const char	*tipo;
	char		nombre[120];
	float		ms;			// < 0: nota sin duracion
	float		desde;		// ms desde el inicio del cuadro
	int			hilo;		// 0 = hilo principal
	int			nivel;
};

#define MAX_EVENTOS 512

static int				s_estado = -1;			// -1 sin leer, 0 apagado, 1 encendido
static float			s_umbral = 30.0f;
static CRITICAL_SECTION	s_cs;
static FILE				*s_f = NULL;
static double			s_freq = 1.0;
static DWORD			s_hiloPrincipal = 0;
static long long		s_t0 = 0;				// inicio del cuadro
static float			s_marca[8];
static Evento			s_ev[MAX_EVENTOS];
static int				s_nEv = 0;
static int				s_perdidos = 0;
static __declspec(thread) int t_nivel = 0;

// Resumen
static long long		s_resT0 = 0;
static int				s_resN = 0, s_res33 = 0, s_res50 = 0, s_res100 = 0;
static float			s_resMax = 0.0f;
static long long		s_cuadro = 0;

// Contadores (ver RomPerf_Count)
static int				s_cnt[4], s_cntBytes[4];
static long long		s_resCnt[4], s_resBytes[4];

static long long Ahora()
{
	LARGE_INTEGER t;
	QueryPerformanceCounter(&t);
	return t.QuadPart;
}

static float Ms(long long a, long long b)
{
	return (float) ((double) (b - a) * 1000.0 / s_freq);
}

// ---------------------------------------------------------------------------------------------
// Vigia: cuando un cuadro lleva 45 ms (y otra vez a los 90), otro hilo detiene un instante al hilo
// que dibuja y apunta en que funciones esta parado. Asi se ve que llamada es la que espera.
// ---------------------------------------------------------------------------------------------
#define MAX_PILA 26
static HANDLE			s_hPrincipal = NULL;
static volatile LONG	s_cuadroId = 0;
static void				*s_pila[2][MAX_PILA];
static int				s_nPila[2] = { 0, 0 };
static float			s_pilaMs[2];
static bool				s_simbolos = false;

static int TomaPila(void **pila)
{
	int n = 0;
	CONTEXT c;
	memset(&c, 0, sizeof(c));
	c.ContextFlags = CONTEXT_CONTROL | CONTEXT_INTEGER;
	if(!GetThreadContext(s_hPrincipal, &c))
		return 0;
	__try
	{
		while(n < MAX_PILA && c.Rip)
		{
			pila[n++] = (void *) c.Rip;
			DWORD64 base = 0;
			PRUNTIME_FUNCTION f = RtlLookupFunctionEntry(c.Rip, &base, NULL);
			if(f)
			{
				PVOID datos = NULL;
				DWORD64 marco = 0;
				RtlVirtualUnwind(UNW_FLAG_NHANDLER, base, c.Rip, f, &c, &datos, &marco, NULL);
			}
			else
			{
				// Funcion hoja: la direccion de regreso esta en la cima de la pila
				c.Rip = *(DWORD64 *) c.Rsp;
				c.Rsp += 8;
			}
		}
	}
	__except(EXCEPTION_EXECUTE_HANDLER)
	{
	}
	return n;
}

static DWORD WINAPI Vigia(LPVOID)
{
	LONG visto = -1;
	int tomadas = 0;
	for(;;)
	{
		Sleep(3);
		long long t0 = s_t0;
		LONG id = s_cuadroId;
		if(t0 == 0 || s_hPrincipal == NULL)
			continue;
		if(id != visto)
		{
			visto = id;
			tomadas = 0;
		}
		float ms = Ms(t0, Ahora());
		if(tomadas < 2 && ms >= (tomadas ? 70.0f : 30.0f))
		{
			void *pila[MAX_PILA];
			int n = 0;
			// Mientras el hilo principal esta detenido no se pide memoria ni se escribe: podria tener el candado
			if(SuspendThread(s_hPrincipal) != (DWORD) -1)
			{
				n = TomaPila(pila);
				ResumeThread(s_hPrincipal);
			}
			EnterCriticalSection(&s_cs);
			if(s_cuadroId == id && n > 0)
			{
				memcpy(s_pila[tomadas], pila, sizeof(void *) * n);
				s_nPila[tomadas] = n;
				s_pilaMs[tomadas] = ms;
			}
			LeaveCriticalSection(&s_cs);
			++tomadas;
		}
	}
}

static void EscribePila(int cual)
{
	fprintf(s_f, "      PILA a los %.0f ms del cuadro:\n", s_pilaMs[cual]);
	for(int i = 0; i < s_nPila[cual]; ++i)
	{
		void *dir = s_pila[cual][i];
		HMODULE mod = NULL;
		char ruta[MAX_PATH] = "?";
		const char *nombre = ruta;
		unsigned long long desp = 0;
		if(GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCSTR) dir, &mod) && mod)
		{
			GetModuleFileNameA(mod, ruta, MAX_PATH);
			const char *barra = strrchr(ruta, '\\');
			nombre = barra ? barra + 1 : ruta;
			desp = (unsigned long long) ((char *) dir - (char *) mod);
		}
		char simbolo[sizeof(SYMBOL_INFO) + 200];
		SYMBOL_INFO *s = (SYMBOL_INFO *) simbolo;
		memset(simbolo, 0, sizeof(simbolo));
		s->SizeOfStruct = sizeof(SYMBOL_INFO);
		s->MaxNameLen = 190;
		DWORD64 d = 0;
		if(s_simbolos && SymFromAddr(GetCurrentProcess(), (DWORD64) dir, &d, s))
			fprintf(s_f, "          %s+0x%llx  %s+0x%llx\n", nombre, desp, s->Name, (unsigned long long) d);
		else
			fprintf(s_f, "          %s+0x%llx\n", nombre, desp);
	}
}

// ---------------------------------------------------------------------------------------------
// Perfilador (3 dic 2026): con ROM_PerfSet("perfil", 1) otro hilo toma la pila del hilo que dibuja
// cada milisegundo; con ROM_PerfSet("perfil", 0) se detiene y escribe en rom_perfil.txt en que
// funciones se fue el tiempo. Solo con el medidor encendido (perflog).
// ---------------------------------------------------------------------------------------------
#define PERFIL_MAX 90000
struct MuestraPerfil { unsigned char n; void *pila[MAX_PILA]; };
static MuestraPerfil	*s_perfil = NULL;
static volatile LONG	s_perfilN = 0;
static volatile LONG	s_perfilOn = 0;
static HANDLE			s_perfilHilo = NULL;
static long long		s_perfilT0 = 0;
static long long		s_perfilCuadro0 = 0;

static DWORD WINAPI HiloPerfil(LPVOID)
{
	timeBeginPeriod(1);
	while(s_perfilOn)
	{
		Sleep(1);
		if(s_hPrincipal == NULL || s_perfilN >= PERFIL_MAX)
			continue;
		MuestraPerfil &m = s_perfil[s_perfilN];
		int n = 0;
		if(SuspendThread(s_hPrincipal) != (DWORD) -1)
		{
			n = TomaPila(m.pila);
			ResumeThread(s_hPrincipal);
		}
		if(n > 0)
		{
			m.n = (unsigned char) n;
			++s_perfilN;
		}
	}
	timeEndPeriod(1);
	return 0;
}

struct NombrePerfil { std::string nombre; bool juego; };

static const NombrePerfil &NombreDe(void *dir, std::map<void *, NombrePerfil> &memo)
{
	std::map<void *, NombrePerfil>::iterator it = memo.find(dir);
	if(it != memo.end())
		return it->second;
	NombrePerfil np;
	np.juego = false;
	HMODULE mod = NULL;
	char ruta[MAX_PATH] = "?";
	const char *modulo = ruta;
	if(GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCSTR) dir, &mod) && mod)
	{
		GetModuleFileNameA(mod, ruta, MAX_PATH);
		const char *barra = strrchr(ruta, '\\');
		modulo = barra ? barra + 1 : ruta;
		np.juego = (mod == GetModuleHandleA(NULL));
	}
	char simbolo[sizeof(SYMBOL_INFO) + 200];
	SYMBOL_INFO *s = (SYMBOL_INFO *) simbolo;
	memset(simbolo, 0, sizeof(simbolo));
	s->SizeOfStruct = sizeof(SYMBOL_INFO);
	s->MaxNameLen = 190;
	DWORD64 d = 0;
	if(s_simbolos && SymFromAddr(GetCurrentProcess(), (DWORD64) dir, &d, s))
		np.nombre = np.juego ? std::string(s->Name) : (std::string(modulo) + "!" + s->Name);
	else
		np.nombre = std::string(modulo) + "!?";
	return memo.insert(std::make_pair(dir, np)).first->second;
}

static void EscribeTabla(FILE *f, const char *titulo, std::map<std::string, int> &cuenta, int total, int cuantos)
{
	std::vector<std::pair<int, std::string> > v;
	for(std::map<std::string, int>::iterator it = cuenta.begin(); it != cuenta.end(); ++it)
		v.push_back(std::make_pair(it->second, it->first));
	std::sort(v.begin(), v.end());
	fprintf(f, "\n-- %s --\n", titulo);
	for(int i = (int) v.size() - 1, k = 0; i >= 0 && k < cuantos; --i, ++k)
		fprintf(f, "  %5.1f %%  %6d  %s\n", 100.0 * v[i].first / total, v[i].first, v[i].second.c_str());
}

static void PerfilEmpieza()
{
	if(!RomPerf_On() || s_perfilOn)
		return;
	if(s_perfil == NULL)
		s_perfil = (MuestraPerfil *) VirtualAlloc(NULL, sizeof(MuestraPerfil) * PERFIL_MAX, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
	if(s_perfil == NULL)
		return;
	s_perfilN = 0;
	s_perfilT0 = Ahora();
	s_perfilCuadro0 = s_cuadro;
	s_perfilOn = 1;
	s_perfilHilo = CreateThread(NULL, 0, HiloPerfil, NULL, 0, NULL);
}

static void PerfilTermina(const char *etiqueta)
{
	if(!s_perfilOn)
		return;
	s_perfilOn = 0;
	if(s_perfilHilo)
	{
		WaitForSingleObject(s_perfilHilo, 2000);
		CloseHandle(s_perfilHilo);
		s_perfilHilo = NULL;
	}
	int total = (int) s_perfilN;
	FILE *f = fopen("rom_perfil.txt", "a");
	if(f == NULL || total == 0)
	{
		if(f) fclose(f);
		return;
	}
	float seg = Ms(s_perfilT0, Ahora()) / 1000.0f;
	long long cuadros = s_cuadro - s_perfilCuadro0;
	char hora[32];
	Hora(hora);
	fprintf(f, "\n==== PERFIL %s  %s: %d muestras en %.1f s, %lld cuadros (%.1f FPS, %.1f ms por cuadro) ====\n",
		hora, etiqueta ? etiqueta : "", total, seg, cuadros, cuadros / seg, cuadros ? seg * 1000.0f / cuadros : 0.0f);

	std::map<void *, NombrePerfil> memo;
	std::map<std::string, int> propio, incluido, juego, modulo;
	for(int i = 0; i < total; ++i)
	{
		MuestraPerfil &m = s_perfil[i];
		const NombrePerfil &hoja = NombreDe(m.pila[0], memo);
		++propio[hoja.nombre];
		++modulo[hoja.juego ? std::string("(juego)") : hoja.nombre.substr(0, hoja.nombre.find('!'))];
		std::set<std::string> vistos;
		bool yaJuego = false;
		for(int k = 0; k < m.n; ++k)
		{
			const NombrePerfil &np = NombreDe(m.pila[k], memo);
			if(vistos.insert(np.nombre).second)
				++incluido[np.nombre];
			if(np.juego && !yaJuego)
			{
				yaJuego = true;
				// La funcion del juego mas honda, y si esta dentro de Windows, en que modulo
				++juego[hoja.juego ? np.nombre : (np.nombre + "  -> " + hoja.nombre.substr(0, hoja.nombre.find('!')))];
			}
		}
	}
	EscribeTabla(f, "Donde esta parado, por modulo", modulo, total, 15);
	EscribeTabla(f, "Funcion del juego mas honda (-> modulo de Windows donde espera o trabaja)", juego, total, 70);
	EscribeTabla(f, "Funcion exacta donde esta parado (hoja)", propio, total, 50);
	EscribeTabla(f, "Incluyendo lo que llama", incluido, total, 90);
	fclose(f);
}

static void RomPerfil_Empieza()
{
	PerfilEmpieza();
}

static void RomPerfil_Termina(int etiqueta)
{
	char texto[32];
	sprintf(texto, "tramo %d", etiqueta);
	PerfilTermina(texto);
}

int RomPerf_On()
{
	if(s_estado >= 0)
		return s_estado;

	int valor = IniKey("perf log", 0);
	const char *cmd = GetCommandLineA();
	if(valor == 0 && cmd != NULL && strstr(cmd, " perflog") != NULL)
		valor = 1;

	if(valor == 0)
	{
		s_estado = 0;
		return 0;
	}

	s_umbral = (valor <= 1) ? 30.0f : (float) valor;
	LARGE_INTEGER f;
	QueryPerformanceFrequency(&f);
	s_freq = (double) f.QuadPart;
	InitializeCriticalSection(&s_cs);
	s_f = fopen("rom_perf.log", "a");
	if(s_f)
	{
		SYSTEMTIME t;
		GetLocalTime(&t);
		LeeAjustes();
		fprintf(s_f, "\n==== %04d-%02d-%02d %02d:%02d:%02d medidor encendido, umbral %.0f ms, cache %d s, precarga %d ====\n",
			t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, s_umbral, (int) s_cacheSeg, (int) s_precarga);
		fflush(s_f);
	}
	if(s_f)
	{
		SymSetOptions(SYMOPT_DEFERRED_LOADS | SYMOPT_UNDNAME);
		s_simbolos = SymInitialize(GetCurrentProcess(), NULL, TRUE) ? true : false;
		CreateThread(NULL, 0, Vigia, NULL, 0, NULL);
	}
	s_estado = s_f ? 1 : 0;
	return s_estado;
}

static void Hora(char *texto)
{
	SYSTEMTIME t;
	GetLocalTime(&t);
	sprintf(texto, "%02d:%02d:%02d.%03d", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds);
}

static void CierraCuadro(long long ahora)
{
	float total = Ms(s_t0, ahora);
	char hora[32];

	++s_cuadro;
	++s_resN;
	if(total > 33.4f) ++s_res33;
	if(total > 50.0f) ++s_res50;
	if(total > 100.0f) ++s_res100;
	if(total > s_resMax) s_resMax = total;
	for(int i = 0; i < 4; ++i)
	{
		s_resCnt[i] += s_cnt[i];
		s_resBytes[i] += s_cntBytes[i];
	}

	// Hay algo que contar: cuadro lento, o una carga larga aunque el cuadro no lo sea
	bool lento = (total >= s_umbral);
	if(lento)
	{
		Hora(hora);
		fprintf(s_f, "%s CUADRO %lld  %.1f ms |", hora, s_cuadro, total);
		float previo = 0.0f;
		for(int i = 1; i < 8; ++i)
		{
			if(s_marca[i] > 0.0f)
			{
				fprintf(s_f, " %s %.1f", SECCIONES[i], s_marca[i] - previo);
				previo = s_marca[i];
			}
		}
		fprintf(s_f, " fuera %.1f | buferes: vert %d (%d KB) ind %d (%d KB) creados %d cambiados %d\n", total - previo,
			s_cnt[0], s_cntBytes[0] / 1024, s_cnt[1], s_cntBytes[1] / 1024, s_cnt[2], s_cnt[3]);

		float resto = 0.0f;
		int nResto = 0;
		for(int i = 0; i < s_nEv; ++i)
		{
			Evento &e = s_ev[i];
			if(e.ms < 0.0f)
				fprintf(s_f, "      @%6.1f           %*s%s %s\n", e.desde, e.nivel * 2, "", e.tipo, e.nombre);
			else if(e.ms >= 0.5f)
				fprintf(s_f, "      @%6.1f %7.2f ms %*s%s%s %s\n", e.desde, e.ms, e.nivel * 2, "", e.hilo ? "[otro hilo] " : "", e.tipo, e.nombre);
			else if(e.nivel == 0)
			{
				resto += e.ms;
				++nResto;
			}
		}
		if(nResto)
			fprintf(s_f, "      + %d cargas cortas, %.2f ms en total\n", nResto, resto);
		if(s_perdidos)
			fprintf(s_f, "      + %d apuntes sin espacio\n", s_perdidos);
		for(int i = 0; i < 2; ++i)
		{
			if(s_nPila[i])
				EscribePila(i);
		}
	}

	// Resumen cada 10 s
	if(Ms(s_resT0, ahora) >= 10000.0f)
	{
		float seg = Ms(s_resT0, ahora) / 1000.0f;
		Hora(hora);
		fprintf(s_f, "%s RESUMEN %.0f s: %d cuadros, %.1f FPS de media, peor %.1f ms, >33 ms: %d, >50 ms: %d, >100 ms: %d\n",
			hora, seg, s_resN, s_resN / seg, s_resMax, s_res33, s_res50, s_res100);
		fprintf(s_f, "             buferes en esos %.0f s (cambio de bufer %s): vert %lld (%lld KB) ind %lld (%lld KB) creados %lld cambiados %lld\n",
			seg, s_bufer ? "SI" : "no", s_resCnt[0], s_resBytes[0] / 1024, s_resCnt[1], s_resBytes[1] / 1024, s_resCnt[2], s_resCnt[3]);
		memset(s_resCnt, 0, sizeof(s_resCnt));
		memset(s_resBytes, 0, sizeof(s_resBytes));
		s_resT0 = ahora;
		s_resN = s_res33 = s_res50 = s_res100 = 0;
		s_resMax = 0.0f;
		fflush(s_f);
	}
	else if(lento)
		fflush(s_f);
}

void RomPerf_Mark(int seccion)
{
	if(!RomPerf_On())
		return;

	long long ahora = Ahora();

	if(seccion == 0)
	{
		EnterCriticalSection(&s_cs);
		if(s_hiloPrincipal == 0)
		{
			s_hiloPrincipal = GetCurrentThreadId();
			s_resT0 = ahora;
			DuplicateHandle(GetCurrentProcess(), GetCurrentThread(), GetCurrentProcess(), &s_hPrincipal, 0, FALSE, DUPLICATE_SAME_ACCESS);
		}
		else
			CierraCuadro(ahora);
		s_t0 = ahora;
		++s_cuadroId;
		s_nPila[0] = s_nPila[1] = 0;
		s_nEv = 0;
		s_perdidos = 0;
		memset(s_marca, 0, sizeof(s_marca));
		memset(s_cnt, 0, sizeof(s_cnt));
		memset(s_cntBytes, 0, sizeof(s_cntBytes));
		LeaveCriticalSection(&s_cs);
	}
	else if(seccion > 0 && seccion < 8 && s_t0)
		s_marca[seccion] = Ms(s_t0, ahora);
}

static void Apunta(const char *tipo, const char *nombre, float ms, long long t0, int nivel)
{
	if(s_hiloPrincipal == 0)
		return;		// todavia no hay cuadros (arranque): no interesa

	EnterCriticalSection(&s_cs);
	if(s_nEv < MAX_EVENTOS)
	{
		Evento &e = s_ev[s_nEv++];
		e.tipo = tipo;
		strncpy(e.nombre, nombre ? nombre : "", sizeof(e.nombre) - 1);
		e.nombre[sizeof(e.nombre) - 1] = 0;
		e.ms = ms;
		e.desde = Ms(s_t0, t0);
		e.hilo = (GetCurrentThreadId() != s_hiloPrincipal) ? 1 : 0;
		e.nivel = nivel;
	}
	else
		++s_perdidos;
	LeaveCriticalSection(&s_cs);
}

void RomPerf_Note(const char *tipo, const char *nombre)
{
	if(!RomPerf_On())
		return;
	Apunta(tipo, nombre, -1.0f, Ahora(), t_nivel);
}

void RomPerf_Count(int cual, int bytes)
{
	if(cual < 0 || cual >= 4 || !RomPerf_On() || GetCurrentThreadId() != s_hiloPrincipal)
		return;
	++s_cnt[cual];
	s_cntBytes[cual] += bytes;
}

long long RomPerf_Ticks()
{
	return Ahora();
}

int RomPerf_Over(long long t0, float ms)
{
	return Ms(t0, Ahora()) >= ms ? 1 : 0;
}

void RomPerf_Since(const char *tipo, const char *nombre, long long t0)
{
	if(!RomPerf_On())
		return;
	Apunta(tipo, nombre, Ms(t0, Ahora()), t0, t_nivel);
}

RomPerfScope::RomPerfScope(const char *tipo, const char *nombre)
{
	m_on = RomPerf_On();
	if(!m_on)
		return;
	m_tipo = tipo;
	strncpy(m_nombre, nombre ? nombre : "", sizeof(m_nombre) - 1);
	m_nombre[sizeof(m_nombre) - 1] = 0;
	m_t0 = Ahora();
	++t_nivel;
}

RomPerfScope::~RomPerfScope()
{
	if(!m_on)
		return;
	--t_nivel;
	float ms = Ms(m_t0, Ahora());
	// Las cargas instantaneas (ya estaban en memoria) no se apuntan
	if(ms >= 0.05f)
		Apunta(m_tipo, m_nombre, ms, m_t0, t_nivel);
}
