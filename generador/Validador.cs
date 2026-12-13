using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

// Compara cada receta generada con su original. Recibe la receta RELEÍDA del texto que se
// va a escribir, no el objeto que armó el Transformador, así también queda cubierto el
// escritor de JSON. Cualquier diferencia que no sea la esperada corta la corrida antes de
// tocar la carpeta de salida.
internal static class Validador
{
    public static void Validar(RecetaOrigen origen, JsonObject nueva)
    {
        string id = origen.Id;
        JsonObject original = origen.Json;

        if (Json.Tiene(nueva, "requiresTrait")) Fallo(id, "la copia conserva requiresTrait.");

        // ---- Mismo tamaño y misma forma ------------------------------------------------
        // Las letras pueden cambiar (claves clonadas); los separadores y las casillas
        // vacías tienen que estar exactamente donde estaban.
        if (Receta.Ancho(nueva) != Receta.Ancho(original) || Receta.Alto(nueva) != Receta.Alto(original))
            Fallo(id, "cambió width o height.");

        string patronOriginal = Receta.Patron(original, id);
        string patronNuevo = Receta.Patron(nueva, id);
        if (patronNuevo.Length != patronOriginal.Length) Fallo(id, "cambió el largo del patrón.");
        for (int i = 0; i < patronOriginal.Length; i++)
        {
            char a = patronOriginal[i], b = patronNuevo[i];
            bool libreA = Receta.EsSeparador(a) || Receta.EsVacio(a);
            bool libreB = Receta.EsSeparador(b) || Receta.EsVacio(b);
            if (libreA != libreB || (libreA && a != b))
                Fallo(id, $"cambió la forma del patrón: \"{patronOriginal}\" -> \"{patronNuevo}\".");
        }

        // ---- Claves --------------------------------------------------------------------
        JsonObject ingredientesOriginales = Receta.Ingredientes(original, id);
        JsonObject ingredientesNuevos = Receta.Ingredientes(nueva, id);
        List<(int Pos, string Clave)> casillasOriginales = Receta.Casillas(patronOriginal);
        List<(int Pos, string Clave)> casillasNuevas = Receta.Casillas(patronNuevo);

        var usadas = casillasNuevas.Select(c => c.Clave).ToHashSet();
        foreach (string clave in usadas)
            if (ingredientesNuevos[clave] is not JsonObject)
                Fallo(id, $"el patrón usa la clave '{clave}' y no hay un ingrediente con esa clave.");
        foreach (var (clave, _) in ingredientesNuevos)
        {
            if (!usadas.Contains(clave)) Fallo(id, $"la clave '{clave}' no se usa en el patrón.");
            if (clave.Length != 1 || Receta.EsSeparador(clave[0]) || Receta.EsVacio(clave[0]))
                Fallo(id, $"'{clave}' no sirve como clave de ingrediente.");
        }

        // ---- Casilla por casilla: el mismo ingrediente, salvo la cantidad ---------------
        var totalOriginal = new Dictionary<string, int>();
        var totalNuevo = new Dictionary<string, int>();
        var minimo = new Dictionary<string, int>();
        var maximo = new Dictionary<string, int>();
        for (int i = 0; i < casillasOriginales.Count; i++)
        {
            string claveOriginal = casillasOriginales[i].Clave;
            var a = (JsonObject)ingredientesOriginales[claveOriginal]!;
            var b = (JsonObject)ingredientesNuevos[casillasNuevas[i].Clave]!;
            if (!JsonNode.DeepEquals(SinCantidad(a), SinCantidad(b)))
                Fallo(id, $"la casilla {i + 1} ya no lleva el mismo ingrediente: {Json.EnLinea(a)} -> {Json.EnLinea(b)}.");

            int cantidad = Receta.Cantidad(b, id);
            totalOriginal[claveOriginal] = totalOriginal.GetValueOrDefault(claveOriginal) + Receta.Cantidad(a, id);
            totalNuevo[claveOriginal] = totalNuevo.GetValueOrDefault(claveOriginal) + cantidad;
            minimo[claveOriginal] = Math.Min(minimo.GetValueOrDefault(claveOriginal, cantidad), cantidad);
            maximo[claveOriginal] = Math.Max(maximo.GetValueOrDefault(claveOriginal, cantidad), cantidad);
        }

        // ---- Totales por clave del original ----------------------------------------------
        Regla regla = Transformador.ReglaDe(original, id);
        foreach (var (clave, total) in totalOriginal)
        {
            var ingrediente = (JsonObject)ingredientesOriginales[clave]!;
            int esperado = Transformador.TotalNuevo(total, Transformador.Factor(regla, ingrediente));
            if (totalNuevo[clave] != esperado)
                Fallo(id, $"la clave '{clave}' ({Receta.Codigo(ingrediente)}) suma {totalNuevo[clave]} y debía sumar {esperado} (regla {regla}, original {total}).");
            if (maximo[clave] - minimo[clave] > 1)
                Fallo(id, $"la clave '{clave}' quedó repartida de forma despareja ({minimo[clave]} a {maximo[clave]} por casilla).");
        }

        // ---- Todo lo demás, igual y en el mismo orden -----------------------------------
        List<string> esperadas = original.Select(p => p.Key).Where(k => !Json.EsNombre(k, "requiresTrait")).ToList();
        List<string> reales = nueva.Select(p => p.Key).ToList();
        if (!esperadas.SequenceEqual(reales))
            Fallo(id, $"cambiaron las propiedades: [{string.Join(", ", esperadas)}] -> [{string.Join(", ", reales)}].");

        foreach (var (clave, valor) in original)
        {
            if (Json.EsNombre(clave, "requiresTrait") || Json.EsNombre(clave, "ingredientPattern")
                                                      || Json.EsNombre(clave, "ingredients")) continue;

            JsonNode? esperado = Json.EsNombre(clave, "output") && valor is JsonObject salida ? Receta.Copiar(salida) : valor;
            if (!JsonNode.DeepEquals(esperado, nueva[clave])) Fallo(id, $"cambió '{clave}'.");
        }
    }

    // El ingrediente con los códigos calificados y sin cantidad, para comparar "todo lo demás".
    private static JsonObject SinCantidad(JsonObject ingrediente)
    {
        JsonObject copia = Receta.Copiar(ingrediente);
        foreach (string clave in copia.Select(p => p.Key).ToList())
            if (Json.EsNombre(clave, "quantity") || Json.EsNombre(clave, "stackSize"))
                copia.Remove(clave);
        return copia;
    }

    private static void Fallo(string id, string mensaje) =>
        throw new ErrorDeGeneracion($"Validación fallida en {id}: {mensaje}");
}
