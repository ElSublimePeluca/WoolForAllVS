using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

// De una receta del Sastre a su copia para todas las clases: sin requiresTrait y con el
// costo aumentado. El patrón conserva su forma; lo que sube es el "quantity" de cada casilla.
internal static class Transformador
{
    public static Regla ReglaDe(JsonObject receta, string id)
    {
        if (Receta.Codigo(Receta.Salida(receta, id)) == Config.CodigoKit) return Regla.C;

        JsonObject ingredientes = Receta.Ingredientes(receta, id);
        bool llevaKit = Receta.Casillas(Receta.Patron(receta, id))
            .Select(casilla => ingredientes[casilla.Clave] as JsonObject)
            .Any(ingrediente => ingrediente is not null && Receta.Codigo(ingrediente) == Config.CodigoKit);
        return llevaKit ? Regla.A : Regla.B;
    }

    // Por cuánto se multiplica el total de un ingrediente. Las herramientas no se
    // consumen (pierden durabilidad) y los materiales estructurales quedan como están.
    public static decimal Factor(Regla regla, JsonObject ingrediente)
    {
        string codigo = Receta.Codigo(ingrediente) ?? "";
        bool fijo = Receta.EsHerramienta(ingrediente)
                    || Config.CodigosFijos.Any(patron => Receta.Coincide(patron, codigo));
        return regla switch
        {
            Regla.A => codigo == Config.CodigoKit ? Config.MultiplicadorKit : 1m,
            Regla.B => fijo ? 1m : Config.MultiplicadorSinKit,
            Regla.C => fijo ? 1m : Config.MultiplicadorKitDeCostura,
            _ => throw new InvalidOperationException($"Regla desconocida: {regla}"),
        };
    }

    public static int TotalNuevo(int total, decimal factor) => (int)Math.Ceiling(total * factor);

    public static JsonObject Transformar(RecetaOrigen origen, out Regla regla, List<string> avisos)
    {
        string id = origen.Id;
        JsonObject receta = origen.Json;
        string patron = Receta.Patron(receta, id);
        JsonObject ingredientes = Receta.Ingredientes(receta, id);
        regla = ReglaDe(receta, id);

        if (Receta.CantidadDeCasillas(patron) != Receta.Ancho(receta) * Receta.Alto(receta))
            throw new ErrorDeGeneracion(
                $"{id}: el patrón no tiene width x height casillas, así que el juego tampoco carga la receta " +
                "de Wool. Agregarla a Config.Excluir hasta que Wool la corrija.");

        // En qué lugares del string del patrón aparece cada clave.
        var posiciones = new Dictionary<string, List<int>>();
        foreach (var (pos, clave) in Receta.Casillas(patron))
        {
            if (ingredientes[clave] is not JsonObject)
                throw new ErrorDeGeneracion($"{id}: el patrón usa la clave '{clave}' y no hay un ingrediente con esa clave.");
            if (!posiciones.TryGetValue(clave, out List<int>? lista)) posiciones[clave] = lista = [];
            lista.Add(pos);
        }

        // Letras para las claves clonadas: mayúsculas que la receta no use.
        var libres = new Queue<char>(
            Enumerable.Range('A', 26).Select(c => (char)c)
                .Where(c => !ingredientes.ContainsKey(c.ToString())));

        char[] patronNuevo = patron.ToCharArray();
        var ingredientesNuevos = new JsonObject();
        foreach (var (clave, nodo) in ingredientes)
        {
            if (!posiciones.TryGetValue(clave, out List<int>? pos))
            {
                avisos.Add($"{id}: la clave '{clave}' no se usa en el patrón; no se copia.");
                continue;
            }

            var ingrediente = (JsonObject)nodo!;
            int casillas = pos.Count;
            int cantidadOriginal = Receta.Cantidad(ingrediente, id);
            int total = casillas * cantidadOriginal;
            int nuevo = TotalNuevo(total, Factor(regla, ingrediente));
            if (nuevo == total)
            {
                ingredientesNuevos[clave] = Receta.Copiar(ingrediente);
                continue;
            }

            // El total nuevo se reparte entre las mismas casillas. Si no da justo, las
            // últimas "resto" casillas (en orden de lectura) llevan una unidad más, y para
            // eso necesitan una clave propia: un clon del ingrediente con otra cantidad.
            // El juego base hace lo mismo en armor/tailoredgambeson.json (claves L y M).
            int porCasilla = nuevo / casillas;
            int resto = nuevo % casillas;
            ingredientesNuevos[clave] = porCasilla == cantidadOriginal
                ? Receta.Copiar(ingrediente)
                : Receta.Copiar(ingrediente, porCasilla);
            if (resto == 0) continue;

            if (!libres.TryDequeue(out char letra))
                throw new ErrorDeGeneracion($"{id}: no quedan letras libres para clonar la clave '{clave}'.");
            ingredientesNuevos[letra.ToString()] = Receta.Copiar(ingrediente, porCasilla + 1);
            foreach (int p in pos.Skip(casillas - resto)) patronNuevo[p] = letra;
        }

        var nueva = new JsonObject();
        foreach (var (clave, valor) in receta)
        {
            if (Json.EsNombre(clave, "requiresTrait")) continue;

            if (Json.EsNombre(clave, "ingredientPattern")) nueva[clave] = new string(patronNuevo);
            else if (Json.EsNombre(clave, "ingredients")) nueva[clave] = ingredientesNuevos;
            else if (Json.EsNombre(clave, "output") && valor is JsonObject salida) nueva[clave] = Receta.Copiar(salida);
            else nueva[clave] = valor?.DeepClone();
        }
        return nueva;
    }

    // ---- Fila de referencia.tsv -------------------------------------------------------

    public static Fila Fila(RecetaOrigen origen, Regla regla, JsonObject nueva)
    {
        string id = origen.Id;
        var (sastre, herramienta) = Costo(origen.Json, id);
        var (woolForAll, _) = Costo(nueva, id);

        JsonObject salida = Receta.Salida(nueva, id);
        string codigo = Receta.Codigo(salida) ?? "?";
        int cantidad = Receta.Cantidad(salida, id);

        return new Fila(origen.Archivo, origen.Indice, cantidad == 1 ? codigo : $"{cantidad} {codigo}",
            regla, sastre, woolForAll, herramienta);
    }

    // Total por código, en el orden en que cada código aparece en el patrón. Dos claves
    // con el mismo código se suman. Las herramientas van aparte porque no se consumen.
    private static (string Materiales, string Herramientas) Costo(JsonObject receta, string id)
    {
        JsonObject ingredientes = Receta.Ingredientes(receta, id);
        var totales = new List<(string Codigo, int Total)>();
        var herramientas = new List<string>();
        foreach (var (_, clave) in Receta.Casillas(Receta.Patron(receta, id)))
        {
            var ingrediente = (JsonObject)ingredientes[clave]!;
            string codigo = Receta.Codigo(ingrediente) ?? "?";
            if (Receta.EsHerramienta(ingrediente))
            {
                if (!herramientas.Contains(codigo)) herramientas.Add(codigo);
                continue;
            }

            int cantidad = Receta.Cantidad(ingrediente, id);
            int en = totales.FindIndex(t => t.Codigo == codigo);
            if (en < 0) totales.Add((codigo, cantidad));
            else totales[en] = (codigo, totales[en].Total + cantidad);
        }

        return (string.Join(", ", totales.Select(t => $"{t.Total} {t.Codigo}")),
            herramientas.Count == 0 ? "-" : string.Join(", ", herramientas));
    }
}
