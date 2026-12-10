#pragma once
// ----------------------------------------------------------------------------
// Mando nativo (XInput). Runes Of Mods, etapa 7, pasos 1 y 2 (5 dic 2026).
// Se incluye solo desde GameControl.cpp. Lee el mando cada cuadro y alimenta
// las mismas funciones que usan el teclado y el raton (RunBinding,
// RotateCamera, ZoomCamera y el movimiento de CGameMain), asi que mando,
// teclado y raton funcionan a la vez.
//
// Paginas de hechizos (diseno v2, 5 dic 2026): con RT, LT, RB o LB sostenido,
// A, B, X, Y y la cruceta lanzan otra pagina ([page_rt], [page_lt], [page_rb],
// [page_lb] en gamepad.ini). Un toque corto de RB o LB, sin usar su pagina,
// cambia de enemigo. R3 sostenido + palanca derecha = acercar o alejar; R3
// tocado = fijar o soltar enemigo (sin enemigo, camara atras).
//
// Ajustes en gamepad.ini, junto al ejecutable (carpeta Resource). Con
// enabled=0 el juego queda como antes.
// ----------------------------------------------------------------------------
#include <windows.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>
#include <string>

#define ROMPAD_ACT_CLICK_L		0x10000001
#define ROMPAD_ACT_CLICK_R		0x10000002
#define ROMPAD_ACT_ZOOM_IN		0x10000003
#define ROMPAD_ACT_ZOOM_OUT		0x10000004
#define ROMPAD_ACT_INTERACT		0x10000005	// usar lo que haya cerca; si no hay nada, saltar

#define ROMPAD_ACT_R3			0x10000007	// R3: sostener = zoom con la palanca derecha; tocar = fijar enemigo
#define ROMPAD_ACT_CANCEL		0x10000008	// cancelar el hechizo que espera lugar
#define ROMPAD_ACT_SHIFTCLICK	0x10000009	// Mayus + clic (en la mochila: elegir cantidad)

#define ROMPAD_NUM_BUTTONS		12			// botones fisicos sin gatillos ni LB/RB (esos cambian de pagina)
#define ROMPAD_PAGE_BUTTONS		8			// los primeros 8 (A, B, X, Y y cruceta) cambian con la pagina
#define ROMPAD_NUM_LAYERS		5			// 0 = sin pagina, 1 = RT, 2 = LT, 3 = RB, 4 = LB
#define ROMPAD_NUM_MODS			4			// RT, LT, RB, LB

struct RomXInputGamepad
{
	WORD	wButtons;
	BYTE	bLeftTrigger;
	BYTE	bRightTrigger;
	SHORT	sThumbLX;
	SHORT	sThumbLY;
	SHORT	sThumbRX;
	SHORT	sThumbRY;
};

struct RomXInputState
{
	DWORD				dwPacketNumber;
	RomXInputGamepad	Gamepad;
};

// Lo que lanza un boton: una tecla (code) o una accion del juego por su nombre
// (name, por ejemplo ACTIONBAR2BUTTON1). Vacio = nada.
struct RomPadAction
{
	int				code;
	std::string		name;

	RomPadAction()									{ code = 0; }
	bool	IsEmpty() const							{ return code == 0 && name.empty(); }
	void	Set(const char* text)
	{
		code = 0;
		name.clear();
		while ( *text == ' ' || *text == '\t' )
			text++;
		if ( *text == 0 )
			return;
		if ( *text >= '0' && *text <= '9' )
			code = (int)strtoul(text, NULL, 0);		// decimal o 0x..
		else
		{
			name = text;
			while ( !name.empty() && (name[name.size() - 1] == ' ' || name[name.size() - 1] == '\t') )
				name.erase(name.size() - 1);
		}
	}
};

class CRomGamePad
{
public:
	typedef DWORD (WINAPI *GetStateFn)(DWORD, RomXInputState*);

	CRomGamePad()
	{
		m_init = false;
		m_enabled = false;
		m_getState = NULL;
		m_user = -1;
		m_scanTime = 0.0f;
		memset(m_connected, 0, sizeof(m_connected));
		m_moving = false;
		m_camX = 0.0f;
		m_camY = 0.0f;
		m_layer = 0;
		m_pageShown = 0;
		m_ui = NULL;
		m_menu = false;
		m_menuCheck = 0.0f;
		m_curX = 0.0f;
		m_curY = 0.0f;
		memset(m_down, 0, sizeof(m_down));
		memset(m_modDown, 0, sizeof(m_modDown));
		memset(m_modTime, 0, sizeof(m_modTime));
		memset(m_modUsed, 0, sizeof(m_modUsed));
		m_r3Down = false;
		m_r3Time = 0.0f;
		m_r3Zoomed = false;
		m_rightIdle = 10.0f;
		m_fullTime = 0.0f;
		m_aim = false;
		m_hasSaved = false;
		m_savedX = 0;
		m_savedY = 0;
	}

	// Nombre en gamepad.ini, mascara de XInput y valor por defecto en cada capa.
	// Paginas: RT = barra 1, casillas 4 a 11; LT = barra 1, 12 a 19;
	// RB = barra 2, 1 a 8; LB = barra 2, 9 a 16. Orden: X, Y, B, A, izq, arriba, der, abajo.
	struct ButtonDef { const char* name; WORD mask; const char* def[ROMPAD_NUM_LAYERS]; };

	static const ButtonDef* Buttons()
	{
		static const ButtonDef defs[ROMPAD_NUM_BUTTONS] = {
			{ "X",			0x4000, { "0x31",				"ACTIONBAR1BUTTON4",	"ACTIONBAR1BUTTON12",	"ACTIONBAR2BUTTON1",	"ACTIONBAR2BUTTON9" } },
			{ "Y",			0x8000, { "0x32",				"ACTIONBAR1BUTTON5",	"ACTIONBAR1BUTTON13",	"ACTIONBAR2BUTTON2",	"ACTIONBAR2BUTTON10" } },
			{ "B",			0x2000, { "0x33",				"ACTIONBAR1BUTTON6",	"ACTIONBAR1BUTTON14",	"ACTIONBAR2BUTTON3",	"ACTIONBAR2BUTTON11" } },
			{ "A",			0x1000, { "0x10000005",			"ACTIONBAR1BUTTON7",	"ACTIONBAR1BUTTON15",	"ACTIONBAR2BUTTON4",	"ACTIONBAR2BUTTON12" } },
			{ "DPadLeft",	0x0004, { "TARGETPREVIOUSENEMY","ACTIONBAR1BUTTON8",	"ACTIONBAR1BUTTON16",	"ACTIONBAR2BUTTON5",	"ACTIONBAR2BUTTON13" } },
			{ "DPadUp",		0x0001, { "LUA:RomPad_CycleFriend(1)",	"ACTIONBAR1BUTTON9",	"ACTIONBAR1BUTTON17",	"ACTIONBAR2BUTTON6",	"ACTIONBAR2BUTTON14" } },
			{ "DPadRight",	0x0008, { "TARGETNEARESTENEMY",	"ACTIONBAR1BUTTON10",	"ACTIONBAR1BUTTON18",	"ACTIONBAR2BUTTON7",	"ACTIONBAR2BUTTON15" } },
			{ "DPadDown",	0x0002, { "LUA:RomPad_CycleFriend(-1)",	"ACTIONBAR1BUTTON11",	"ACTIONBAR1BUTTON19",	"ACTIONBAR2BUTTON8",	"ACTIONBAR2BUTTON16" } },
			{ "Back",		0x0020, { "TOGGLEBACKPACK",		"", "", "", "" } },
			{ "Start",		0x0010, { "LUA:RomMenuPad_Toggle()",	"", "", "", "" } },
			{ "L3",			0x0040, { "TOGGLEAUTORUN",		"", "", "", "" } },
			{ "R3",			0x0080, { "0x10000007",			"", "", "", "" } },
		};
		return defs;
	}

	void Init()
	{
		m_init = true;

		char ini[MAX_PATH];
		GetModuleFileNameA(NULL, ini, MAX_PATH);
		char* slash = strrchr(ini, '\\');
		if ( slash )
			slash[1] = 0;
		strcat_s(ini, MAX_PATH, "gamepad.ini");

		m_enabled		= GetPrivateProfileIntA("gamepad", "enabled", 1, ini) != 0;
		m_deadMove		= ReadFloat(ini, "deadzone_move",	0.24f);
		m_deadCamera	= ReadFloat(ini, "deadzone_camera",	0.22f);
		m_yawSpeed		= ReadFloat(ini, "camera_yaw_speed",	3.14f);		// radianes por segundo a fondo (180 grados)
		m_pitchSpeed	= ReadFloat(ini, "camera_pitch_speed",	2.1f);		// 120 grados
		m_accelMax		= ReadFloat(ini, "camera_accel",		1.5f);		// a fondo por un rato, el giro sube hasta esto
		m_followRate	= ReadFloat(ini, "camera_follow",		1.6f);		// giro solo al correr de lado (0 = nada)
		m_pitchDefault	= ReadFloat(ini, "camera_pitch_default", -0.25f);	// altura a la que vuelve la camara
		m_pitchReturn	= ReadFloat(ini, "camera_pitch_return",	0.8f);		// que tan rapido vuelve (0 = nada)
		m_zoomSpeed		= ReadFloat(ini, "zoom_speed",		70.0f);		// unidades por segundo
		m_softTarget	= GetPrivateProfileIntA("gamepad", "soft_target", 1, ini) != 0;
		m_tapTime		= ReadFloat(ini, "trigger_tap_time",	0.30f);		// toque corto del gatillo, en segundos
		m_invertY		= GetPrivateProfileIntA("gamepad", "invert_y", 0, ini) != 0;
		m_triggerOn		= GetPrivateProfileIntA("gamepad", "trigger_threshold", 60, ini);
		m_menuMode		= GetPrivateProfileIntA("gamepad", "menu_mode", 1, ini) != 0;
		m_faceTarget	= GetPrivateProfileIntA("gamepad", "face_target", 1, ini) != 0;
		m_cursorSpeed	= ReadFloat(ini, "cursor_speed",	1100.0f);	// pixeles por segundo a fondo

		static const char* sections[ROMPAD_NUM_LAYERS] = { "buttons", "page_rt", "page_lt", "page_rb", "page_lb" };
		const ButtonDef* defs = Buttons();
		char text[128];
		for ( int layer = 0; layer < ROMPAD_NUM_LAYERS; layer++ )
		{
			for ( int i = 0; i < ROMPAD_NUM_BUTTONS; i++ )
			{
				if ( layer > 0 && i >= ROMPAD_PAGE_BUTTONS )
					continue;		// Back, Start, L3 y R3 no cambian con la pagina
				// "?" distingue "no esta en el archivo" (valor por defecto) de "vacio" (nada)
				GetPrivateProfileStringA(sections[layer], defs[i].name, "?", text, sizeof(text), ini);
				m_action[layer][i].Set((text[0] == '?') ? defs[i].def[layer] : text);
			}
		}
		// Toque corto de RT, LT, RB y LB (sin usar su pagina)
		static const char* modNames[ROMPAD_NUM_MODS] = { "RT", "LT", "RB", "LB" };
		static const char* modDefs[ROMPAD_NUM_MODS] = { "", "", "TARGETNEARESTENEMY", "TARGETPREVIOUSENEMY" };
		for ( int m = 0; m < ROMPAD_NUM_MODS; m++ )
		{
			GetPrivateProfileStringA("buttons", modNames[m], "?", text, sizeof(text), ini);
			m_modAction[m].Set((text[0] == '?') ? modDefs[m] : text);
		}

		if ( !m_enabled )
			return;

		static const char* dlls[] = { "xinput1_4.dll", "xinput9_1_0.dll", "xinput1_3.dll" };
		for ( int i = 0; i < 3 && m_getState == NULL; i++ )
		{
			HMODULE module = LoadLibraryA(dlls[i]);
			if ( module )
				m_getState = (GetStateFn)GetProcAddress(module, "XInputGetState");
		}
		if ( m_getState == NULL )
			m_enabled = false;
	}

	// Se llama cada cuadro desde CGameControl::Update, ya dentro del mundo.
	void Update(float elapsedTime, CUi* ui)
	{
		m_ui = ui;
		if ( !m_init )
			Init();
		if ( !m_enabled )
			return;

		// Solo con la ventana del juego al frente
		DWORD pid = 0;
		GetWindowThreadProcessId(GetForegroundWindow(), &pid);
		if ( pid != GetCurrentProcessId() )
		{
			Release();
			return;
		}

		// Se leen TODOS los mandos conectados y se juntan (Windows puede tener dos
		// a la vez: el de Xbox mas uno virtual o un segundo mando). Antes se tomaba
		// solo el primero y, si Wilo usaba el otro, el juego no recibia nada.
		// Los lugares vacios se revisan cada 2 s (preguntar por uno desconectado es lento).
		m_scanTime -= elapsedTime;
		bool scan = m_scanTime <= 0.0f;
		if ( scan )
			m_scanTime = 2.0f;

		RomXInputState state;
		memset(&state, 0, sizeof(state));
		RomXInputGamepad& merged = state.Gamepad;
		bool any = false;
		int bestL = 0, bestR = 0;
		for ( DWORD i = 0; i < 4; i++ )
		{
			if ( !m_connected[i] && !scan )
				continue;
			RomXInputState one;
			memset(&one, 0, sizeof(one));
			m_connected[i] = (m_getState(i, &one) == ERROR_SUCCESS);
			if ( !m_connected[i] )
				continue;
			any = true;
			const RomXInputGamepad& g = one.Gamepad;
			merged.wButtons |= g.wButtons;
			if ( g.bLeftTrigger > merged.bLeftTrigger )	merged.bLeftTrigger = g.bLeftTrigger;
			if ( g.bRightTrigger > merged.bRightTrigger )	merged.bRightTrigger = g.bRightTrigger;
			// De cada palanca manda la del mando que este mas inclinada
			int l = (int)g.sThumbLX * g.sThumbLX + (int)g.sThumbLY * g.sThumbLY;
			if ( l > bestL ) { bestL = l; merged.sThumbLX = g.sThumbLX; merged.sThumbLY = g.sThumbLY; }
			int r = (int)g.sThumbRX * g.sThumbRX + (int)g.sThumbRY * g.sThumbRY;
			if ( r > bestR ) { bestR = r; merged.sThumbRX = g.sThumbRX; merged.sThumbRY = g.sThumbRY; }
		}
		if ( !any )
		{
			if ( m_user >= 0 )
				Release();
			m_user = -1;
			return;
		}
		m_user = 0;

		const RomXInputGamepad& pad = state.Gamepad;

		// --- Modo menu: hay alguna ventana abierta? (se pregunta 5 veces por segundo)
		if ( m_menuMode )
		{
			m_menuCheck -= elapsedTime;
			if ( m_menuCheck <= 0.0f )
			{
				m_menuCheck = 0.2f;
				bool menu = CheckMenu();
				if ( menu && !m_menu )
					RestoreCursor();
				else if ( !menu && m_menu )
					SaveCursor();
				m_menu = menu;
			}
		}
		float cursorX = 0.0f, cursorY = 0.0f;

		// --- Modo apuntar: un hechizo de area espera su lugar (tormenta, etc.).
		// El puntero salta al enemigo marcado (o al centro), la palanca izquierda lo
		// mueve, A lo coloca y B lo cancela.
		{
			eCastSpellState cs = g_pGameMain->GetCastSpellState();
			bool aim = (cs == CASTSPELL_WAITING_LOCATION || cs == CASTSPELL_WAITING_LOCATION_EXTRA);
			if ( aim && !m_aim )
				AimStart();
			m_aim = aim;
		}

		// --- RT, LT, RB, LB: pagina de hechizos -------------------------
		bool modNow[ROMPAD_NUM_MODS];
		BYTE triggerValue[2] = { pad.bRightTrigger, pad.bLeftTrigger };
		for ( int t = 0; t < 2; t++ )
			modNow[t] = triggerValue[t] > (m_modDown[t] ? m_triggerOn / 2 : m_triggerOn);
		modNow[2] = (pad.wButtons & 0x0200) != 0;
		modNow[3] = (pad.wButtons & 0x0100) != 0;
		for ( int m = 0; m < ROMPAD_NUM_MODS; m++ )
		{
			bool down = modNow[m];
			if ( down )
				m_modTime[m] += elapsedTime;
			if ( down == m_modDown[m] )
				continue;
			m_modDown[m] = down;
			if ( down )
			{
				m_modTime[m] = 0.0f;
				m_modUsed[m] = false;
				if ( m_layer == 0 )
					m_layer = m + 1;			// manda el que se apreto primero
			}
			else
			{
				// Toque corto sin haber usado la pagina: accion propia (RB/LB = cambiar enemigo)
				if ( !m_modUsed[m] && m_modTime[m] <= m_tapTime && !m_modAction[m].IsEmpty() )
				{
					Fire(m_modAction[m], true);
					Fire(m_modAction[m], false);
				}
				if ( m_layer == m + 1 )
				{
					m_layer = 0;
					for ( int o = 0; o < ROMPAD_NUM_MODS; o++ )
						if ( m_modDown[o] ) { m_layer = o + 1; break; }
				}
			}
		}

		// Indicador de pagina: avisa a la interfaz (addon RomMapaBarras) que pagina se sostiene
		{
			int page = m_menu ? 0 : m_layer;
			if ( page != m_pageShown )
			{
				m_pageShown = page;
				lua_State* L = g_pKeyBinding ? g_pKeyBinding->GetLuaState() : NULL;
				char line[64];
				sprintf(line, "if RomPad_Page then RomPad_Page(%d) end", page);
				if ( L && luaL_dostring(L, line) != 0 )
					lua_pop(L, 1);
			}
		}

		// --- Botones -------------------------------------------------------
		const ButtonDef* defs = Buttons();
		float zoom = 0.0f;
		for ( int i = 0; i < ROMPAD_NUM_BUTTONS; i++ )
		{
			bool down = (pad.wButtons & defs[i].mask) != 0;

			if ( down != m_down[i] )
			{
				m_down[i] = down;
				if ( down )
				{
					// La capa se decide al apretar; al soltar se suelta esa misma accion
					int layer = m_menu ? 0 : m_layer;		// con ventana abierta no hay paginas
					if ( layer > 0 )
					{
						if ( i >= ROMPAD_PAGE_BUTTONS || m_action[layer][i].IsEmpty() )
							layer = 0;
						else
							m_modUsed[layer - 1] = true;
					}
					m_held[i] = m_action[layer][i];
					// Apuntando: A coloca el hechizo, B lo cancela (con o sin pagina)
					if ( m_aim )
					{
						if ( defs[i].mask == 0x1000 ) m_held[i].Set("0x10000001");
						if ( defs[i].mask == 0x2000 ) m_held[i].Set("0x10000008");
					}
					// Con una ventana abierta y sin gatillo: A = clic, X = clic derecho,
					// B = cerrar, cruceta = mover el puntero.
					if ( m_menu && layer == 0 )
					{
						switch ( defs[i].mask )
						{
						case 0x1000: m_held[i].Set("0x10000001"); break;
						case 0x4000: m_held[i].Set("0x10000002"); break;
						case 0x8000: m_held[i].Set("0x10000009"); break;
						case 0x2000: m_held[i].Set("TOGGLEGAMEMENU"); break;
						case 0x0001: case 0x0002: case 0x0004: case 0x0008: m_held[i].Set("0x10000006"); break;
						}
					}
					if ( m_held[i].code == ROMPAD_ACT_R3 )
					{
						m_r3Down = true;
						m_r3Time = 0.0f;
						m_r3Zoomed = false;
					}
					Fire(m_held[i], true);
				}
				else
				{
					if ( m_held[i].code == ROMPAD_ACT_R3 )
					{
						m_r3Down = false;
						if ( !m_r3Zoomed && m_r3Time <= m_tapTime )
							g_pGameMain->RomPadLockToggle();
					}
					Fire(m_held[i], false);
					m_held[i] = RomPadAction();
				}
			}

			if ( down )
			{
				if ( m_held[i].code == ROMPAD_ACT_ZOOM_IN )
					zoom += 1.0f;
				else if ( m_held[i].code == ROMPAD_ACT_ZOOM_OUT )
					zoom -= 1.0f;
				else if ( m_held[i].code == 0x10000006 )
				{
					// Cruceta en modo menu: puntero despacio, para afinar
					if ( defs[i].mask == 0x0001 ) cursorY -= 0.35f;
					if ( defs[i].mask == 0x0002 ) cursorY += 0.35f;
					if ( defs[i].mask == 0x0004 ) cursorX -= 0.35f;
					if ( defs[i].mask == 0x0008 ) cursorX += 0.35f;
				}
			}
		}
		if ( m_r3Down )
			m_r3Time += elapsedTime;

		// --- Palanca izquierda: movimiento ---------------------------------
		float x, y;
		Stick(pad.sThumbLX, pad.sThumbLY, m_deadMove, x, y);
		if ( m_menu || m_aim )
		{
			// Modo menu o apuntar: la palanca izquierda mueve el puntero y el personaje se queda quieto
			float len = sqrtf(x * x + y * y);
			cursorX += x * len;
			cursorY -= y * len;
			x = 0.0f;
			y = 0.0f;
		}
		if ( cursorX != 0.0f || cursorY != 0.0f )
			MoveCursor(cursorX * m_cursorSpeed * elapsedTime, cursorY * m_cursorSpeed * elapsedTime);
		if ( x != 0.0f || y != 0.0f )
		{
			if ( !m_moving )
			{
				m_moving = true;
				g_pGameMain->ToggleAutoRune(2);		// quita autocorrer, seguir y andar con clic
				g_pGameMain->ClearMoveToPoint();
			}
			g_pGameMain->SetPadMove(x, y);
		}
		else if ( m_moving )
		{
			m_moving = false;
			g_pGameMain->SetPadMove(0.0f, 0.0f);
		}

		// --- Palanca derecha: camara ---------------------------------------
		Stick(pad.sThumbRX, pad.sThumbRY, m_deadCamera, x, y);
		if ( m_r3Down )
		{
			// R3 sostenido: arriba acerca, abajo aleja; la camara no gira
			if ( y != 0.0f )
			{
				zoom += y * 1.5f;
				m_r3Zoomed = true;
			}
			x = 0.0f;
			y = 0.0f;
		}
		if ( x != 0.0f || y != 0.0f )
		{
			m_rightIdle = 0.0f;
			// Curva: fino cerca del centro, rapido a fondo
			float len = sqrtf(x * x + y * y);
			x *= len;
			y *= len;
			// Aceleracion: a fondo de lado por mas de 0.3 s el giro sube poco a poco
			if ( fabsf(x) > 0.85f )
				m_fullTime += elapsedTime;
			else
				m_fullTime = 0.0f;
			float ramp = (m_fullTime - 0.3f) / 0.5f;
			ramp = ramp < 0.0f ? 0.0f : (ramp > 1.0f ? 1.0f : ramp);
			x *= 1.0f + (m_accelMax - 1.0f) * ramp;

			if ( g_pGameMain->GetCameraYReverse() != m_invertY )
				y = -y;
		}
		else
		{
			m_rightIdle += elapsedTime;
			m_fullTime = 0.0f;
		}
		if ( zoom != 0.0f )
			g_pGameMain->ZoomCamera(zoom * m_zoomSpeed * elapsedTime);
		// Arranque y frenado cortos (unas 7 centesimas) para que no de tirones
		float blend = 1.0f - expf(-elapsedTime / 0.07f);
		m_camX += (x - m_camX) * blend;
		m_camY += (y - m_camY) * blend;
		if ( fabsf(m_camX) < 0.001f ) m_camX = 0.0f;
		if ( fabsf(m_camY) < 0.001f ) m_camY = 0.0f;
		// Camara libre: no gira al personaje (con el mando el personaje sigue a la palanca izquierda)
		if ( m_camX != 0.0f || m_camY != 0.0f )
			g_pGameMain->RotateCamera(-m_camX * m_yawSpeed * elapsedTime, m_camY * m_pitchSpeed * elapsedTime, false);
		// Camara estilo Zelda: sigue al enemigo fijado, gira al correr de lado, la altura vuelve sola
		if ( !m_menu && !m_r3Down )
			g_pGameMain->RomPadCamera(elapsedTime, m_rightIdle, m_followRate, m_pitchDefault, m_pitchReturn);
	}

	// Suelta todo (se pierde el foco, se desconecta el mando o se sale del mundo).
	void Release()
	{
		for ( int i = 0; i < ROMPAD_NUM_BUTTONS; i++ )
		{
			if ( m_down[i] )
			{
				m_down[i] = false;
				Fire(m_held[i], false);
				m_held[i] = RomPadAction();
			}
		}
		memset(m_modDown, 0, sizeof(m_modDown));
		m_r3Down = false;
		m_layer = 0;
		m_camX = 0.0f;
		m_camY = 0.0f;
		if ( m_moving )
		{
			m_moving = false;
			g_pGameMain->SetPadMove(0.0f, 0.0f);
		}
	}

protected:
	static float ReadFloat(const char* ini, const char* key, float def)
	{
		char text[64];
		GetPrivateProfileStringA("gamepad", key, "", text, sizeof(text), ini);
		if ( text[0] == 0 )
			return def;
		return (float)atof(text);
	}

	// Alguna ventana del juego abierta? Se pregunta a la interfaz (Lua).
	bool CheckMenu()
	{
		lua_State* L = g_pKeyBinding ? g_pKeyBinding->GetLuaState() : NULL;
		if ( L == NULL )
			return false;
		static const char* script =
			"local function v(n) local f = getglobal(n); return f and f:IsVisible(); end "
			"RomPadMenu = 0; if RomPad_IsMenu then RomPadMenu = RomPad_IsMenu(); return; end "
			"if ( GetLeftFrame() or GetCenterFrame() or GetDoublewideFrame() or GetFullScreenFrame() "
			"or v('BagFrame') or v('WorldMapFrame') or v('GameMenuFrame') or v('SpeakFrame') "
			"or v('BootyFrame') or v('LootFrame') or v('RomMenuPadFrame') ) "
			"then RomPadMenu = 1; end";
		if ( luaL_dostring(L, script) != 0 )
		{
			lua_pop(L, 1);
			return false;
		}
		lua_getglobal(L, "RomPadMenu");
		bool menu = lua_tonumber(L, -1) != 0;
		lua_pop(L, 1);
		return menu;
	}

	// Mueve el puntero como lo haria el raton (guarda las fracciones de pixel)
	void MoveCursor(float dx, float dy)
	{
		m_curX += dx;
		m_curY += dy;
		int ix = (int)m_curX;
		int iy = (int)m_curY;
		if ( ix == 0 && iy == 0 )
			return;
		m_curX -= ix;
		m_curY -= iy;
		POINT point;
		if ( GetCursorPos(&point) )
			SetCursorPos(point.x + ix, point.y + iy);
	}

	// Al empezar a apuntar, el puntero va al enemigo marcado; si no hay, al centro
	void AimStart()
	{
		CRoleSprite* target = g_pGameMain->GetPlayer() ? g_pGameMain->GetPlayer()->GetTargetSprite() : NULL;
		HWND window = GetForegroundWindow();
		if ( target && target->GetCanAttackState() && !target->GetDeadState() && window )
		{
			CRuVector3 point = target->GetPos();
			g_pGameMain->WorldToScreen(point);
			RECT rect;
			if ( GetClientRect(window, &rect) && point.m_x >= 0.0f && point.m_y >= 0.0f && point.m_x < rect.right && point.m_y < rect.bottom )
			{
				POINT p;
				p.x = (LONG)point.m_x;
				p.y = (LONG)point.m_y;
				if ( ClientToScreen(window, &p) )
				{
					SetCursorPos(p.x, p.y);
					return;
				}
			}
		}
		CenterCursor();
	}

	// El puntero se acuerda de donde quedo la ultima vez que hubo una ventana
	void SaveCursor()
	{
		POINT point;
		if ( GetCursorPos(&point) )
		{
			m_savedX = point.x;
			m_savedY = point.y;
			m_hasSaved = true;
		}
	}

	void RestoreCursor()
	{
		HWND window = GetForegroundWindow();
		RECT rect;
		POINT origin = { 0, 0 };
		if ( m_hasSaved && window && GetClientRect(window, &rect) && ClientToScreen(window, &origin)
			&& m_savedX >= origin.x && m_savedX < origin.x + rect.right
			&& m_savedY >= origin.y && m_savedY < origin.y + rect.bottom )
			SetCursorPos(m_savedX, m_savedY);
		else
			CenterCursor();
	}

	// Al abrirse una ventana por primera vez, el puntero va al centro del juego
	void CenterCursor()
	{
		HWND window = GetForegroundWindow();
		RECT rect;
		POINT point;
		if ( window && GetClientRect(window, &rect) )
		{
			point.x = (rect.left + rect.right) / 2;
			point.y = (rect.top + rect.bottom) / 2;
			if ( ClientToScreen(window, &point) )
				SetCursorPos(point.x, point.y);
		}
	}

	// Zona muerta circular y reescalado a 0..1
	static void Stick(SHORT sx, SHORT sy, float dead, float& x, float& y)
	{
		x = sx / 32767.0f;
		y = sy / 32767.0f;
		float len = sqrtf(x * x + y * y);
		if ( len <= dead )
		{
			x = 0.0f;
			y = 0.0f;
			return;
		}
		float scaled = (len - dead) / (1.0f - dead);
		if ( scaled > 1.0f )
			scaled = 1.0f;
		x = x / len * scaled;
		y = y / len * scaled;
	}

	void Fire(const RomPadAction& action, bool down)
	{
		// El juego solo deja lanzar habilidades desde una tecla real: mientras atiende
		// el teclado apaga la marca "interfaz actualizandose" (interface.cpp). Un boton
		// del mando es una tecla real, asi que se hace lo mismo.
		bool wasUpdate = m_ui ? m_ui->IsUpdate() : false;
		if ( m_ui )
			m_ui->SetUpdateState(false);
		// Al apretar un hechizo sin enemigo marcado se toma el del centro de la pantalla,
		// y el personaje mira al objetivo antes de lanzar
		if ( IsSkill(action) )
		{
			if ( down && m_softTarget )
				g_pGameMain->RomPadSoftTarget(false);
			if ( m_faceTarget )
				g_pGameMain->RomPadFaceTarget();
		}
		FireNow(action, down);
		if ( m_ui )
			m_ui->SetUpdateState(wasUpdate);
	}

	static bool IsSkill(const RomPadAction& action)
	{
		if ( !action.name.empty() )
			return action.name.compare(0, 9, "ACTIONBAR") == 0;
		return (action.code >= '0' && action.code <= '9') || action.code == VK_OEM_MINUS || action.code == VK_OEM_PLUS;
	}

	void FireNow(const RomPadAction& action, bool down)
	{
		if ( action.name.compare(0, 4, "LUA:") == 0 )
		{
			// Corre una linea de Lua de la interfaz al apretar (ej. LUA:RomMenuPad_Toggle())
			lua_State* L = g_pKeyBinding ? g_pKeyBinding->GetLuaState() : NULL;
			if ( down && L && luaL_dostring(L, action.name.c_str() + 4) != 0 )
				lua_pop(L, 1);
			return;
		}
		if ( !action.name.empty() )
		{
			// Accion del juego por su nombre, tenga o no tecla asignada
			if ( g_pKeyBinding )
				g_pKeyBinding->RunBindingByName(action.name.c_str(), !down);
			return;
		}

		switch ( action.code )
		{
		case 0:
		case ROMPAD_ACT_ZOOM_IN:
		case ROMPAD_ACT_ZOOM_OUT:
		case 0x10000006:
		case ROMPAD_ACT_R3:
			break;

		case ROMPAD_ACT_CANCEL:
			if ( down )
				g_pGameMain->SpellStopCasting();
			break;

		case ROMPAD_ACT_SHIFTCLICK:
			{
				// Mayus sostenido mientras se da el clic
				INPUT input[2];
				memset(input, 0, sizeof(input));
				input[0].type = INPUT_KEYBOARD;
				input[0].ki.wVk = VK_SHIFT;
				input[1].type = INPUT_MOUSE;
				if ( down )
				{
					input[1].mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
					SendInput(2, input, sizeof(INPUT));
				}
				else
				{
					memset(input, 0, sizeof(input));
					input[0].mi.dwFlags = MOUSEEVENTF_LEFTUP;
					input[0].type = INPUT_MOUSE;
					input[1].type = INPUT_KEYBOARD;
					input[1].ki.wVk = VK_SHIFT;
					input[1].ki.dwFlags = KEYEVENTF_KEYUP;
					SendInput(2, input, sizeof(INPUT));
				}
			}
			break;

		case ROMPAD_ACT_INTERACT:
			// Hay algo cerca que se pueda usar? Si no, salta.
			if ( down && !g_pGameMain->RomPadInteract() )
				g_pGameMain->Jump();
			break;

		case ROMPAD_ACT_CLICK_L:
		case ROMPAD_ACT_CLICK_R:
			{
				// Clic donde este el puntero, igual que hacia Xpadder
				INPUT input;
				memset(&input, 0, sizeof(input));
				input.type = INPUT_MOUSE;
				if ( action.code == ROMPAD_ACT_CLICK_L )
					input.mi.dwFlags = down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP;
				else
					input.mi.dwFlags = down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP;
				SendInput(1, &input, sizeof(INPUT));
			}
			break;

		default:
			// Una tecla (con Mayus/Ctrl/Alt opcionales en los bits altos):
			// corre lo que el jugador tenga asignado a esa tecla.
			if ( g_pKeyBinding )
				g_pKeyBinding->RunBinding(action.code, !down);
		}
	}

	bool			m_init;
	bool			m_enabled;
	GetStateFn		m_getState;
	int				m_user;
	bool			m_connected[4];
	float			m_scanTime;
	bool			m_moving;
	float			m_camX;
	float			m_camY;
	int				m_layer;
	CUi*			m_ui;
	bool			m_menu;
	bool			m_menuMode;
	bool			m_faceTarget;
	float			m_menuCheck;
	float			m_curX;
	float			m_curY;
	float			m_cursorSpeed;
	bool			m_down[ROMPAD_NUM_BUTTONS];
	RomPadAction	m_held[ROMPAD_NUM_BUTTONS];
	RomPadAction	m_action[ROMPAD_NUM_LAYERS][ROMPAD_NUM_BUTTONS];
	RomPadAction	m_modAction[ROMPAD_NUM_MODS];
	bool			m_modDown[ROMPAD_NUM_MODS];
	float			m_modTime[ROMPAD_NUM_MODS];
	bool			m_modUsed[ROMPAD_NUM_MODS];
	bool			m_r3Down;
	float			m_r3Time;
	bool			m_r3Zoomed;
	float			m_rightIdle;
	float			m_fullTime;
	float			m_accelMax;
	float			m_followRate;
	float			m_pitchDefault;
	float			m_pitchReturn;
	bool			m_softTarget;
	int				m_pageShown;
	bool			m_aim;
	bool			m_hasSaved;
	int				m_savedX;
	int				m_savedY;
	float			m_deadMove;
	float			m_deadCamera;
	float			m_yawSpeed;
	float			m_pitchSpeed;
	float			m_zoomSpeed;
	float			m_tapTime;
	bool			m_invertY;
	int				m_triggerOn;
};
