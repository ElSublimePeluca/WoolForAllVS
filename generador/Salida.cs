using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

// Lo que se escribe: la carpeta del mod y su zip. Los dos salen del mismo mapa
// "ruta dentro del mod -> contenido", así que no pueden diferir.
internal static class Salida
{
    public static string ModInfo(ModWool wool)
    {
        var info = new JsonObject
        {
            ["$schema"] = "https://moddbcdn.vintagestory.at/schema/modinfo.latest.json",
            ["type"] = "content",
            ["modid"] = Config.ModId,
            ["name"] = Config.ModNombre,
            ["description"] = Config.ModDescripcion,
            ["authors"] = new JsonArray(Config.ModAutores.Select(autor => (JsonNode?)autor).ToArray()),
            ["version"] = Config.ModVersion,
            ["website"] = Config.ModSitio,
            // Sin Wool las recetas apuntan a objetos que no existen y el juego llena el
            // log de errores. La versión es la del zip que se leyó: las recetas son las
            // de esa versión y pueden nombrar objetos que una anterior no tiene.
            ["dependencies"] = new JsonObject
            {
                ["game"] = wool.Juego ?? Config.JuegoPorDefecto,
                [Config.ModIdWool] = wool.Version,
            },
        };

        var opciones = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        return info.ToJsonString(opciones).Replace("\r\n", "\n") + "\n";
    }

    public static void EscribirCarpeta(string carpeta, IReadOnlyDictionary<string, byte[]> archivos)
    {
        if (Directory.Exists(carpeta))
        {
            // Se reemplaza entera, para que no sobreviva un archivo de una corrida vieja.
            // Antes de borrar se comprueba que sea una salida de este generador: un
            // --salida mal escrito no tiene que llevarse puesta otra carpeta.
            string modinfo = Path.Combine(carpeta, "modinfo.json");
            bool esNuestra = File.Exists(modinfo) && File.ReadAllText(modinfo).Contains($"\"{Config.ModId}\"");
            bool vacia = !Directory.EnumerateFileSystemEntries(carpeta).Any();
            if (!esNuestra && !vacia)
                throw new ErrorDeGeneracion(
                    $"{carpeta} ya existe y no parece una salida anterior de este generador. No se toca.");
            Directory.Delete(carpeta, recursive: true);
        }

        foreach (var (relativo, contenido) in archivos)
        {
            string destino = Path.Combine(carpeta, relativo.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            File.WriteAllBytes(destino, contenido);
        }
    }

    // modinfo.json queda en la raíz del zip, que es donde lo busca el juego.
    public static void EscribirZip(string rutaZip, IReadOnlyDictionary<string, byte[]> archivos)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(rutaZip)!);
        string temporal = rutaZip + ".tmp";
        using (FileStream flujo = File.Create(temporal))
        using (var zip = new ZipArchive(flujo, ZipArchiveMode.Create))
        {
            foreach (var (relativo, contenido) in archivos.OrderBy(a => a.Key, StringComparer.Ordinal))
            {
                ZipArchiveEntry entrada = zip.CreateEntry(relativo, CompressionLevel.Optimal);
                using Stream destino = entrada.Open();
                destino.Write(contenido);
            }
        }
        File.Move(temporal, rutaZip, overwrite: true);
    }
}
