using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

// Cómo se lee una receta de grid, siguiendo lo que hace el juego (GridRecipe.Resolve y
// CraftingRecipeIngredient en VintagestoryAPI.dll, 1.22.7).
internal static class Receta
{
    public static string Patron(JsonObject receta, string id) =>
        Json.Texto(Json.Prop(receta, "ingredientPattern"))
        ?? throw new ErrorDeGeneracion($"{id}: falta ingredientPattern.");

    public static JsonObject Ingredientes(JsonObject receta, string id) =>
        Json.Prop(receta, "ingredients") as JsonObject
        ?? throw new ErrorDeGeneracion($"{id}: falta ingredients.");

    public static JsonObject Salida(JsonObject receta, string id) =>
        Json.Prop(receta, "output") as JsonObject
        ?? throw new ErrorDeGeneracion($"{id}: falta output.");

    public static string? Rasgo(JsonObject receta) => Json.Texto(Json.Prop(receta, "requiresTrait"));

    // "enabled": false hace que el juego ni cargue la receta.
    public static bool Habilitada(JsonObject receta) => !Json.EsFalso(Json.Prop(receta, "enabled"));

    // El juego usa 3 cuando la receta no declara el tamaño.
    public static int Ancho(JsonObject receta) => Json.Entero(Json.Prop(receta, "width")) ?? 3;
    public static int Alto(JsonObject receta) => Json.Entero(Json.Prop(receta, "height")) ?? 3;

    // Las filas del patrón se separan con coma o con tabulación; el juego saca esos
    // caracteres (y los saltos de línea) antes de contar casillas.
    public static bool EsSeparador(char c) => c is ',' or '\t' or '\r' or '\n';

    public static bool EsVacio(char c) => c is '_' or ' ';

    public static int CantidadDeCasillas(string patron) => patron.Count(c => !EsSeparador(c));

    // Casillas ocupadas en orden de lectura: posición dentro del string y clave.
    public static List<(int Pos, string Clave)> Casillas(string patron)
    {
        var casillas = new List<(int, string)>();
        for (int i = 0; i < patron.Length; i++)
        {
            char c = patron[i];
            if (EsSeparador(c) || EsVacio(c)) continue;
            casillas.Add((i, c.ToString()));
        }
        return casillas;
    }

    // Un código sin dominio toma el del archivo que lo declara. En Wool eso es "wool:",
    // pero la copia vive bajo assets/woolforall/, donde pasaría a ser "woolforall:" y no
    // resolvería. Por eso los códigos se escriben siempre con dominio.
    public static string? Calificar(string? codigo) =>
        codigo is null || codigo.Contains(':') ? codigo : $"{Config.ModIdWool}:{codigo}";

    public static string? Codigo(JsonObject pila) => Calificar(Json.Texto(Json.Prop(pila, "code")));

    public static bool EsHerramienta(JsonObject ingrediente) => Json.EsVerdadero(Json.Prop(ingrediente, "isTool"));

    // "quantity" es un alias de "stackSize" (CraftingRecipeIngredient.Quantity); si no
    // está ninguno de los dos vale 1.
    public static int Cantidad(JsonObject pila, string id)
    {
        JsonNode? cantidad = Json.Prop(pila, "quantity");
        JsonNode? tamano = Json.Prop(pila, "stackSize");
        if (cantidad is not null && tamano is not null)
            throw new ErrorDeGeneracion($"{id}: {Json.EnLinea(pila)} tiene quantity y stackSize a la vez.");

        JsonNode? nodo = cantidad ?? tamano;
        if (nodo is null) return 1;
        if (Json.Entero(nodo) is int n && n >= 1) return n;
        throw new ErrorDeGeneracion($"{id}: cantidad inválida en {Json.EnLinea(pila)}.");
    }

    // Copia de un ingrediente (o de la salida) con los códigos calificados. Si se pasa
    // una cantidad, reemplaza la que hubiera, en el mismo lugar, o se agrega al final.
    public static JsonObject Copiar(JsonObject pila, int? cantidad = null)
    {
        var copia = new JsonObject();
        bool puesta = false;
        foreach (var (clave, valor) in pila)
        {
            if (cantidad is int n && (Json.EsNombre(clave, "quantity") || Json.EsNombre(clave, "stackSize")))
            {
                copia[clave] = n;
                puesta = true;
            }
            else if (Json.EsNombre(clave, "code") && Json.Texto(valor) is string codigo)
            {
                copia[clave] = Calificar(codigo);
            }
            else if (Json.EsNombre(clave, "returnedStack") && valor is JsonObject devuelta)
            {
                copia[clave] = Copiar(devuelta);
            }
            else
            {
                copia[clave] = valor?.DeepClone();
            }
        }
        if (cantidad is int agregada && !puesta) copia["quantity"] = agregada;
        return copia;
    }

    // "game:plank-*" contra "game:plank-oak" o contra el propio "game:plank-*".
    public static bool Coincide(string patron, string codigo)
    {
        string[] partes = patron.Split('*');
        if (partes.Length == 1) return patron == codigo;
        if (!codigo.StartsWith(partes[0], StringComparison.Ordinal)) return false;
        int desde = partes[0].Length;
        for (int i = 1; i < partes.Length - 1; i++)
        {
            int en = codigo.IndexOf(partes[i], desde, StringComparison.Ordinal);
            if (en < 0) return false;
            desde = en + partes[i].Length;
        }
        string final = partes[^1];
        return codigo.Length - desde >= final.Length && codigo.EndsWith(final, StringComparison.Ordinal);
    }
}
