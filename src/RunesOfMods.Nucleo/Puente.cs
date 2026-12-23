using System.Text.Json;

namespace RunesOfMods.Nucleo;

/// <summary>
/// Lista cerrada de órdenes que la interfaz puede pedir. Lo que no esté aquí
/// se rechaza. Cada paso del plan agrega las suyas.
/// </summary>
public static class Puente
{
    public static readonly IReadOnlySet<string> OrdenesPermitidas =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "hola",
            // Barra de título propia (paso 2)
            "ventana.arrastrar", "ventana.redimensionar", "ventana.minimizar", "ventana.maximizar", "ventana.cerrar",
            // Preparación y datos del juego (paso 3)
            "app.estado", "actualizacion.revisar", "actualizacion.instalar", "preparacion.revisarCarpeta", "preparacion.elegirCarpeta", "preparacion.baseDeDatos",
            "preparacion.guardar", "personajes.leer", "personaje.elegir", "personajes.lista", "personaje.borrar", "personaje.recuperar",
            // Permiso y servicios (paso 4)
            "permiso.estado", "permiso.dar", "permiso.deshacer", "app.salir",
            // Encender y apagar (paso 5)
            "servidor.estado", "servidor.probar", "servidor.encender", "servidor.cancelar", "servidor.apagar",
            // Jugar y apagar (paso 6)
            "servidor.jugar", "servidor.dejarEncendido", "servidor.antesDeApagar",
            // Zonas (paso 7)
            "zonas.leer", "zonas.sinMapa", "zonas.abrir", "zonas.cerrar", "zonas.ajustes.leer", "zonas.ajustes.guardar",
            // Ajustes, bitácora y novedades (paso 9)
            "ajustes.leer", "ajustes.guardar", "bitacora.leer", "app.novedades",
            // Conexiones (paso 9, tanda B)
            "conexiones.leer",
            // Tienda y Festividades (M6 y M7)
            "tienda.leer", "tienda.buscarObjeto", "tienda.agregar", "tienda.llenar", "tienda.quitar", "tienda.restaurar", "tienda.cambiarPrecio", "tienda.mover", "tienda.nombrarCategoria",
            "festividades.leer", "festividades.guardar", "festividades.fechas", "tienda.iconos",
            // Addons del juego
            "addons.leer", "addons.cambiar", "addons.agregar", "addons.quitar", "addons.elegirOrigen",
        };

    public sealed record Peticion(string Orden, JsonElement? Datos);

    /// <summary>Lee un mensaje de la interfaz. Devuelve null si no es válido o no está permitido.</summary>
    public static Peticion? Leer(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var raiz = doc.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object) return null;
            if (!raiz.TryGetProperty("orden", out var orden) || orden.ValueKind != JsonValueKind.String) return null;
            var nombre = orden.GetString()!;
            if (!OrdenesPermitidas.Contains(nombre)) return null;
            JsonElement? datos = raiz.TryGetProperty("datos", out var d) ? d.Clone() : null;
            return new Peticion(nombre, datos);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
