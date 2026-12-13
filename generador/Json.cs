using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

// Lectura y escritura de JSON. Se trabaja con JsonNode y no con clases propias para que
// un campo que este generador no conoce pase de la receta de Wool a la copia sin perderse.
internal static class Json
{
    // Los archivos de Wool son JSON estricto salvo por las comas finales.
    private static readonly JsonDocumentOptions Lectura = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    // Sin esto el escritor escapa comillas simples, '+' y todo lo que no sea ASCII.
    private static readonly JsonSerializerOptions Escritura = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static JsonNode Leer(string texto, string origen)
    {
        try
        {
            return JsonNode.Parse(texto, null, Lectura)
                   ?? throw new ErrorDeGeneracion($"{origen}: el archivo está vacío.");
        }
        catch (JsonException e)
        {
            throw new ErrorDeGeneracion($"{origen}: no se pudo leer como JSON ({e.Message})");
        }
    }

    // El juego lee las propiedades sin distinguir mayúsculas ("requiresTrait" y
    // "RequiresTrait" son lo mismo para él), así que acá se buscan igual.
    public static bool EsNombre(string clave, string nombre) =>
        string.Equals(clave, nombre, StringComparison.OrdinalIgnoreCase);

    public static bool Tiene(JsonObject objeto, string nombre) =>
        objeto.Any(p => EsNombre(p.Key, nombre));

    public static JsonNode? Prop(JsonObject objeto, string nombre)
    {
        JsonNode? hallado = null;
        bool hay = false;
        foreach (var (clave, valor) in objeto)
        {
            if (!EsNombre(clave, nombre)) continue;
            if (hay)
                throw new ErrorDeGeneracion(
                    $"La propiedad '{nombre}' aparece dos veces en el mismo objeto, con distinta capitalización.");
            hay = true;
            hallado = valor;
        }
        return hallado;
    }

    public static string? Texto(JsonNode? nodo) =>
        nodo is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null;

    public static int? Entero(JsonNode? nodo) =>
        nodo is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.TryGetValue(out int n) ? n : null;

    public static bool EsVerdadero(JsonNode? nodo) =>
        nodo is JsonValue v && v.GetValueKind() == JsonValueKind.True;

    public static bool EsFalso(JsonNode? nodo) =>
        nodo is JsonValue v && v.GetValueKind() == JsonValueKind.False;

    // ---- Escritura --------------------------------------------------------------------
    //
    // Mismo estilo que los archivos de Wool y de Tailoring for All: una propiedad por
    // línea en la receta y un ingrediente por línea, con el objeto del ingrediente en
    // esa misma línea. Así el diff entre dos versiones de Wool se lee receta por receta.

    public static string EscribirArchivo(IReadOnlyList<JsonObject> recetas, bool comoArreglo)
    {
        var sb = new StringBuilder();
        if (!comoArreglo)
        {
            EscribirReceta(sb, recetas[0], "");
            sb.Append('\n');
            return sb.ToString();
        }

        sb.Append("[\n");
        for (int i = 0; i < recetas.Count; i++)
        {
            EscribirReceta(sb, recetas[i], "\t");
            sb.Append(i < recetas.Count - 1 ? ",\n" : "\n");
        }
        sb.Append("]\n");
        return sb.ToString();
    }

    private static void EscribirReceta(StringBuilder sb, JsonObject receta, string sangria)
    {
        string interior = sangria + "\t";
        sb.Append(sangria).Append("{\n");
        int n = 0;
        foreach (var (clave, valor) in receta)
        {
            sb.Append(interior);
            Valor(sb, clave);
            sb.Append(": ");
            if (EsNombre(clave, "ingredients") && valor is JsonObject ingredientes && ingredientes.Count > 0)
                EscribirIngredientes(sb, ingredientes, interior);
            else
                EnLinea(sb, valor);
            sb.Append(++n < receta.Count ? ",\n" : "\n");
        }
        sb.Append(sangria).Append('}');
    }

    private static void EscribirIngredientes(StringBuilder sb, JsonObject ingredientes, string sangria)
    {
        string interior = sangria + "\t";
        sb.Append("{\n");
        int n = 0;
        foreach (var (clave, valor) in ingredientes)
        {
            sb.Append(interior);
            Valor(sb, clave);
            sb.Append(": ");
            EnLinea(sb, valor);
            sb.Append(++n < ingredientes.Count ? ",\n" : "\n");
        }
        sb.Append(sangria).Append('}');
    }

    public static string EnLinea(JsonNode? nodo)
    {
        var sb = new StringBuilder();
        EnLinea(sb, nodo);
        return sb.ToString();
    }

    private static void EnLinea(StringBuilder sb, JsonNode? nodo)
    {
        switch (nodo)
        {
            case null:
                sb.Append("null");
                break;

            case JsonObject objeto when objeto.Count == 0:
                sb.Append("{}");
                break;

            case JsonObject objeto:
            {
                sb.Append("{ ");
                int n = 0;
                foreach (var (clave, valor) in objeto)
                {
                    if (n++ > 0) sb.Append(", ");
                    Valor(sb, clave);
                    sb.Append(": ");
                    EnLinea(sb, valor);
                }
                sb.Append(" }");
                break;
            }

            case JsonArray arreglo when arreglo.Count == 0:
                sb.Append("[]");
                break;

            case JsonArray arreglo:
            {
                sb.Append("[ ");
                for (int i = 0; i < arreglo.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    EnLinea(sb, arreglo[i]);
                }
                sb.Append(" ]");
                break;
            }

            default:
                sb.Append(nodo.ToJsonString(Escritura));
                break;
        }
    }

    private static void Valor(StringBuilder sb, string texto) =>
        sb.Append(JsonSerializer.Serialize(texto, Escritura));
}
