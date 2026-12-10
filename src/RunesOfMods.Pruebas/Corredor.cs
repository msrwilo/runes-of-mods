using System.Reflection;

namespace RunesOfMods.Pruebas;

/// <summary>Marca un método estático sin parámetros como prueba.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PruebaAttribute : Attribute;

public sealed class FalloDePrueba(string mensaje) : Exception(mensaje);

public static class Afirmar
{
    public static void Igual<T>(T esperado, T real, string? que = null)
    {
        if (!EqualityComparer<T>.Default.Equals(esperado, real))
            throw new FalloDePrueba($"{que ?? "Valor"}: se esperaba «{esperado}» y llegó «{real}»");
    }
    public static void Nulo(object? valor, string? que = null)
    {
        if (valor is not null) throw new FalloDePrueba($"{que ?? "Valor"}: se esperaba nulo y llegó «{valor}»");
    }
    public static void Cierto(bool condicion, string que)
    {
        if (!condicion) throw new FalloDePrueba(que);
    }
}

/// <summary>
/// Corredor de pruebas sin paquetes externos. Devuelve 0 si todo pasa y 1 si algo falla,
/// para que compilar.bat sepa el resultado.
/// </summary>
public static class Corredor
{
    public static int Main()
    {
        var pruebas = typeof(Corredor).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.GetCustomAttribute<PruebaAttribute>() is not null)
            .OrderBy(m => m.DeclaringType!.Name).ThenBy(m => m.Name)
            .ToList();

        int fallidas = 0;
        foreach (var m in pruebas)
        {
            var nombre = $"{m.DeclaringType!.Name}.{m.Name}";
            try
            {
                var r = m.Invoke(null, null);
                if (r is Task t) t.GetAwaiter().GetResult();
                Console.WriteLine($"  bien   {nombre}");
            }
            catch (Exception e)
            {
                fallidas++;
                var causa = e is TargetInvocationException { InnerException: { } i } ? i : e;
                Console.WriteLine($"  FALLÓ  {nombre}: {causa.Message}");
            }
        }
        Console.WriteLine($"PRUEBAS: {pruebas.Count - fallidas} de {pruebas.Count} bien");
        return fallidas == 0 ? 0 : 1;
    }
}
