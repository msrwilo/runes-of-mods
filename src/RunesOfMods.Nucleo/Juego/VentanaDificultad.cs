using System.Text;
using System.Text.RegularExpressions;

namespace RunesOfMods.Nucleo.Juego;

/// <summary>Lo que pasó al instalar o quitar la ventana de dificultad.</summary>
public sealed record ResultadoVentana(bool Ok, bool Cambio, string Frase);

/// <summary>
/// Ventana para elegir la dificultad al entrar a una instancia (pedido de Wilo, 6 dic 2026).
///
/// Cómo lo hace el juego: los portales de las mazmorras con modos llaman a <c>All_ZONE_BOSS_IN123(difícil, normal, fácil, …)</c>
/// o <c>All_ZONE_BOSS_IN12(normal, fácil, …)</c> (<c>Resource\luascript\02437.lua</c>), y el modo sale de un ajuste escondido:
/// <c>EM_RoleValue_ClinetSetting</c> si vas solo o <c>PartyInstanceLv</c> en grupo. Cada modo es una zona aparte
/// (por ejemplo 181 difícil para 12, 182 normal y 183 fácil para 6).
///
/// Lo que hace esto: escribe <c>Resource\luascript\zz_runesofmods_dificultad.lua</c>. El servidor carga primero los scripts
/// numerados y después todos los <c>.lua</c> sueltos de esa carpeta en orden alfabético (<c>GmCommandClass::GM_ReloadPlot</c>,
/// <c>LUA_VMClass::RecursiveLoadAllFile</c>), así que este archivo se carga al último y sus dos funciones reemplazan a las
/// originales. Abren la lista de elegir del propio juego (<c>DialogCreate</c> con <c>EM_LuaDialogType_Select</c>, la misma de
/// los NPC) con solo los modos cuya zona existe en este servidor (<c>Server\Zone_N.ini</c>); los textos son claves del cliente
/// (<c>[INSTANCE_LEVEL_EASY]</c>…), que salen en el idioma del juego. Con un solo modo se entra directo. En grupo, lo que
/// elige el primero vale para los demás durante 30 minutos, para que nadie quede en otra copia de la mazmorra.
///
/// No se compila el cliente ni se toca ningún archivo del juego más que este. Apagar = mover el archivo a los respaldos.
/// El servidor lo lee al arrancar (o con el comando de GM que recarga los scripts).
/// </summary>
public sealed partial class VentanaDificultad(Func<string> carpetaJuego, string carpetaRespaldos, Bitacora bitacora, Func<DateTime>? reloj = null)
{
    public const string NombreArchivo = "zz_runesofmods_dificultad.lua";
    private readonly Func<DateTime> _reloj = reloj ?? (() => DateTime.Now);

    public string Archivo => Path.Combine(carpetaJuego(), "Resource", "luascript", NombreArchivo);
    private string CarpetaServidor => Path.Combine(carpetaJuego(), "Server");

    [GeneratedRegex(@"^Zone_(\d{1,4})\.ini$", RegexOptions.IgnoreCase)]
    private static partial Regex ArchivoDeZona();

    /// <summary>Zonas que existen en este servidor: las que tienen su Server\Zone_N.ini.</summary>
    public static IReadOnlyList<int> ZonasDelServidor(string carpetaServidor)
    {
        if (!Directory.Exists(carpetaServidor)) return [];
        return Directory.EnumerateFiles(carpetaServidor, "Zone_*.ini")
            .Select(f => ArchivoDeZona().Match(Path.GetFileName(f)))
            .Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).Distinct().Order().ToList();
    }

    public bool Instalada => File.Exists(Archivo);

    /// <summary>El script, con la lista de zonas que existen. Solo ASCII: el servidor lee el archivo como bytes.</summary>
    public static string Generar(IEnumerable<int> zonas)
    {
        var lista = new StringBuilder();
        int n = 0;
        foreach (var z in zonas.Distinct().Order())
        {
            lista.Append($"[{z}]=true, ");
            if (++n % 12 == 0) lista.Append("\n\t");
        }
        return Plantilla.Replace("@ZONAS@", lista.ToString().TrimEnd(' ', '\n', '\t'));
    }

    /// <summary>
    /// Encendida: escribe el archivo si falta o si la lista de zonas cambió (la versión anterior se copia a los respaldos).
    /// Apagada: si el archivo está, se mueve a los respaldos (no se borra).
    /// </summary>
    public ResultadoVentana Aplicar(bool encendida)
    {
        try
        {
            var archivo = Archivo;
            if (!encendida)
            {
                if (!File.Exists(archivo)) return new(true, false, Tx.T("dif.ok.yaApagada"));
                var destino = Respaldo("apagado");
                File.Move(archivo, destino);
                bitacora.Info("dificultad.apagar", Tx.T("dif.log.apagada"), $"{archivo} → {destino}");
                return new(true, true, Tx.T("dif.ok.apagada"));
            }
            if (!Directory.Exists(Path.GetDirectoryName(archivo))) return new(false, false, Tx.T("dif.err.sinCarpeta"));
            var zonas = ZonasDelServidor(CarpetaServidor);
            if (zonas.Count == 0) return new(false, false, Tx.T("dif.err.sinZonas"));
            var texto = Generar(zonas);
            if (File.Exists(archivo))
            {
                if (File.ReadAllText(archivo, Encoding.ASCII) == texto) return new(true, false, Tx.T("dif.ok.alDia"));
                File.Copy(archivo, Respaldo("anterior"), true);
            }
            var temporal = Path.Combine(carpetaRespaldos, NombreArchivo + ".tmp");
            Directory.CreateDirectory(carpetaRespaldos);
            File.WriteAllText(temporal, texto, Encoding.ASCII);
            File.Move(temporal, archivo, true);
            bitacora.Info("dificultad.instalar", Tx.T("dif.log.instalada", ("n", zonas.Count)), $"{archivo}; zonas: {string.Join(", ", zonas)}");
            return new(true, true, Tx.T("dif.ok.instalada"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            bitacora.Error("dificultad", Tx.T("dif.err.escribir"), $"{Archivo}\n{e}");
            return new(false, false, Tx.T("dif.err.escribir"));
        }
    }

    // Fuera de Resource\luascript: el servidor también carga los .lua de las subcarpetas.
    private string Respaldo(string tipo)
    {
        Directory.CreateDirectory(carpetaRespaldos);
        var baseNombre = Path.Combine(carpetaRespaldos, $"{Path.GetFileNameWithoutExtension(NombreArchivo)}-{tipo}-{_reloj():yyyyMMdd-HHmmss}");
        var ruta = baseNombre + ".lua.txt";
        for (int i = 2; File.Exists(ruta); i++) ruta = $"{baseNombre}-{i}.lua.txt";
        return ruta;
    }

    /// <summary>
    /// El script. Mismos nombres y argumentos que las funciones del juego (02437.lua); al elegir hace lo mismo que ellas
    /// (ChangeZone con sala -1, DesignLog y el aviso «zona no abierta» si falla).
    /// </summary>
    public const string Plantilla = """
-- Runes Of Mods: ventana para elegir la dificultad al entrar a una instancia.
-- Archivo hecho por Runes Of Mods; se vuelve a escribir solo. Para quitarlo: Runes Of Mods, Ajustes.
-- Reemplaza All_ZONE_BOSS_IN123 y All_ZONE_BOSS_IN12 (originales en 02437.lua): en vez de tomar el modo
-- del ajuste escondido del personaje o del grupo, abre la lista de elegir del juego con los modos que existen.

-- Zonas que existen en este servidor (Server\Zone_N.ini)
RoM_Dif_Zonas = {
	@ZONAS@
}

RoM_Dif_Pendiente = RoM_Dif_Pendiente or {}
RoM_Dif_Grupo = RoM_Dif_Grupo or {}
RoM_Dif_Cancelo = RoM_Dif_Cancelo or {}
RoM_Dif_GrupoSegundos = 1800
RoM_Dif_EsperaSegundos = 5

function RoM_Dif_Entrar(Player, Zona, XX, YY, ZZ, Dir)
	if ChangeZone(Player, Zona, -1, XX, YY, ZZ, Dir) then
		DesignLog(Player, Zona, " last enter Player Lv is "..ReadRoleValue(Player, EM_RoleValue_LV).." and SubLv is "..ReadRoleValue(Player, EM_RoleValue_LV_SUB))
	else
		ScriptMessage(Player, Player, 0, "[WARRING_ZONE_NOT_OPEN]", 0)
	end
end

-- Modos en orden facil, normal, dificil: sin repetir zona y solo los que existen.
function RoM_Dif_Modos(Facil, Normal, Dificil)
	local lista = { {Facil, "[INSTANCE_LEVEL_EASY]"}, {Normal, "[INSTANCE_LEVEL_NORMAL]"}, {Dificil, "[INSTANCE_LEVEL_HARD]"} }
	local modos = {}
	local vistos = {}
	local n = 0
	for i = 1, 3 do
		local z = lista[i][1]
		if z ~= nil and vistos[z] == nil and RoM_Dif_Zonas[z] == true then
			vistos[z] = true
			n = n + 1
			modos[n] = lista[i]
		end
	end
	return modos, n
end

function RoM_Dif_Elegir(Facil, Normal, Dificil, XX, YY, ZZ, Dir)
	local Player = OwnerID()
	local modos, n = RoM_Dif_Modos(Facil, Normal, Dificil)
	if n == 0 then
		ScriptMessage(Player, Player, 0, "[WARRING_ZONE_NOT_OPEN]", 0)
		return
	end
	if n == 1 then
		RoM_Dif_Entrar(Player, modos[1][1], XX, YY, ZZ, Dir)
		return
	end
	local ahora = GetNowTime()
	-- En grupo: lo que eligio el primero vale para los demas un rato, para no quedar en copias distintas.
	local grupo = nil
	if GetPartyID(Player, -1) ~= 0 then
		grupo = tostring(GetPartyID(Player, 1)).."|"..tostring(modos[1][1])
		local g = RoM_Dif_Grupo[grupo]
		if g ~= nil and ahora - g.hora < RoM_Dif_GrupoSegundos then
			for i = 1, n do
				if modos[i][1] == g.zona then
					ScriptMessage(Player, Player, 0, modos[i][2], 0)
					RoM_Dif_Entrar(Player, g.zona, XX, YY, ZZ, Dir)
					return
				end
			end
		end
	end
	-- Una sola ventana a la vez, y una pausa si se acaba de cerrar sin elegir (el portal se vuelve a tocar).
	local p = RoM_Dif_Pendiente[Player]
	if p ~= nil and ahora - p.hora < 120 then return end
	local c = RoM_Dif_Cancelo[Player]
	if c ~= nil and ahora - c < RoM_Dif_EsperaSegundos then return end
	RoM_Dif_Pendiente[Player] = { modos = modos, n = n, XX = XX, YY = YY, ZZ = ZZ, Dir = Dir, grupo = grupo, hora = ahora }
	BeginPlot(Player, "RoM_Dif_Ventana", 0)
end

function RoM_Dif_Ventana()
	local Player = OwnerID()
	local p = RoM_Dif_Pendiente[Player]
	if p == nil then return end
	DialogCreate(Player, EM_LuaDialogType_Select, "[INSTANCE_LEVEL]")
	DialogSetTitle(Player, "[INSTANCE_LEVEL]")
	for i = 1, p.n do
		DialogSelectStr(Player, p.modos[i][2])
	end
	if DialogSendOpen(Player) == false then
		RoM_Dif_Pendiente[Player] = nil
		ScriptMessage(Player, Player, 1, "[SYS_FIXEQ_DATA_ERROR]", 0)
		return
	end
	local r = Hsiang_GetDialogResoult(Player)
	DialogClose(Player)
	RoM_Dif_Pendiente[Player] = nil
	if r ~= nil and r >= 0 and r < p.n then
		local m = p.modos[r + 1]
		if p.grupo ~= nil then
			RoM_Dif_Grupo[p.grupo] = { zona = m[1], hora = GetNowTime() }
		end
		RoM_Dif_Entrar(Player, m[1], p.XX, p.YY, p.ZZ, p.Dir)
	else
		RoM_Dif_Cancelo[Player] = GetNowTime()
	end
end

-- AA = dificil (12), BB = normal (6), CC = facil (6)
function All_ZONE_BOSS_IN123(AA, BB, CC, XX, YY, ZZ, Dir)
	RoM_Dif_Elegir(CC, BB, AA, XX, YY, ZZ, Dir)
end

-- AA = normal (6), BB = facil (6)
function All_ZONE_BOSS_IN12(AA, BB, XX, YY, ZZ, Dir)
	RoM_Dif_Elegir(BB, AA, nil, XX, YY, ZZ, Dir)
end
""";
}
