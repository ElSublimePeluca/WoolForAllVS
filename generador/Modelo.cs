using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

internal enum Regla { A, B, C }

// Una receta tal cual está en el zip de Wool. Archivo es relativo a recipes/grid/ y usa
// '/'; Indice es la posición dentro del arreglo del archivo, desde 0.
internal sealed record RecetaOrigen(string Archivo, int Indice, JsonObject Json)
{
    public string Id => $"{Archivo} #{Indice}";
}

// Un archivo de recetas de Wool. EsArreglo distingue "[ {...}, {...} ]" de un archivo
// que es una sola receta suelta: lo que se escribe conserva la misma forma.
internal sealed record ArchivoWool(string Relativo, bool EsArreglo, IReadOnlyList<JsonObject> Recetas);

internal sealed record ModWool(string RutaZip, string Version, string? Juego, IReadOnlyList<ArchivoWool> Archivos);

// Una fila de referencia.tsv: el costo de una receta antes y después.
internal sealed record Fila(
    string Archivo, int Indice, string Salida, Regla Regla,
    string Sastre, string WoolForAll, string Herramienta)
{
    public string Id => $"{Archivo} #{Indice}";
}

// Un error esperable (falta el zip, una receta no cumple una validación...). Se muestra
// el mensaje y nada más; cualquier otra excepción es un bug y sale con su traza.
internal sealed class ErrorDeGeneracion(string mensaje) : Exception(mensaje);
