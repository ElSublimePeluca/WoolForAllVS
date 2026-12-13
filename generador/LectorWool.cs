using System.IO.Compression;
using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

// Lee las recetas de grid directo del zip de Wool, sin descomprimirlo.
internal static class LectorWool
{
    public static ModWool Leer(string rutaZip)
    {
        if (!File.Exists(rutaZip)) throw new ErrorDeGeneracion($"No existe {rutaZip}.");

        using ZipArchive zip = Abrir(rutaZip);
        var (modid, version, juego) = LeerModInfo(zip)
                                      ?? throw new ErrorDeGeneracion($"{rutaZip}: no tiene modinfo.json en la raíz.");
        if (!string.Equals(modid, Config.ModIdWool, StringComparison.OrdinalIgnoreCase))
            throw new ErrorDeGeneracion($"{rutaZip}: es el mod '{modid}', no '{Config.ModIdWool}'.");

        var archivos = new List<ArchivoWool>();
        foreach (ZipArchiveEntry entrada in zip.Entries.OrderBy(e => Nombre(e), StringComparer.Ordinal))
        {
            string nombre = Nombre(entrada);
            if (!nombre.StartsWith(Config.CarpetaRecetasWool, StringComparison.OrdinalIgnoreCase)) continue;
            if (!nombre.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;

            // Las recetas de compatibilidad con otros mods viven en assets/wool/compatibility/
            // y solo cargan si ese otro mod está instalado; quedan fuera del alcance.
            string relativo = nombre[Config.CarpetaRecetasWool.Length..];
            if (relativo.Split('/').Contains("compatibility", StringComparer.OrdinalIgnoreCase)) continue;

            switch (Json.Leer(Texto(entrada), nombre))
            {
                case JsonArray arreglo:
                    archivos.Add(new ArchivoWool(relativo, true, arreglo
                        .Select((nodo, i) => nodo as JsonObject
                                             ?? throw new ErrorDeGeneracion($"{relativo} #{i}: no es una receta."))
                        .ToList()));
                    break;

                case JsonObject receta:
                    archivos.Add(new ArchivoWool(relativo, false, [receta]));
                    break;

                default:
                    throw new ErrorDeGeneracion($"{nombre}: se esperaba una receta o un arreglo de recetas.");
            }
        }

        if (archivos.Count == 0)
            throw new ErrorDeGeneracion($"{rutaZip}: no tiene recetas en {Config.CarpetaRecetasWool}.");
        return new ModWool(rutaZip, version, juego, archivos);
    }

    // Sin argumento se usa el Wool instalado: el zip de la carpeta Mods del juego cuyo
    // modinfo dice "wool". Si hubiera más de uno, el de versión más alta.
    public static string Buscar()
    {
        string carpeta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VintagestoryData", "Mods");
        if (!Directory.Exists(carpeta))
            throw new ErrorDeGeneracion(
                $"No existe {carpeta}. Pasar la ruta del zip de Wool & More como argumento.");

        var hallados = new List<(string Ruta, string Version)>();
        foreach (string ruta in Directory.EnumerateFiles(carpeta, "*.zip"))
        {
            try
            {
                using ZipArchive zip = Abrir(ruta);
                if (LeerModInfo(zip) is var (modid, version, _)
                    && string.Equals(modid, Config.ModIdWool, StringComparison.OrdinalIgnoreCase))
                    hallados.Add((ruta, version));
            }
            catch (ErrorDeGeneracion)
            {
                // Otro mod, con un modinfo que este lector no entiende. No es el que se busca.
            }
        }

        if (hallados.Count == 0)
            throw new ErrorDeGeneracion(
                $"No hay un zip de Wool & More en {carpeta}. Pasar la ruta del zip como argumento.");
        return hallados.OrderByDescending(h => ClaveDeVersion(h.Version)).ThenBy(h => h.Ruta, StringComparer.Ordinal).First().Ruta;
    }

    private static ZipArchive Abrir(string ruta)
    {
        try
        {
            return ZipFile.OpenRead(ruta);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            throw new ErrorDeGeneracion($"{ruta}: no se pudo abrir como zip ({e.Message})");
        }
    }

    private static (string ModId, string Version, string? Juego)? LeerModInfo(ZipArchive zip)
    {
        ZipArchiveEntry? entrada = zip.Entries.FirstOrDefault(
            e => string.Equals(Nombre(e), "modinfo.json", StringComparison.OrdinalIgnoreCase));
        if (entrada is null) return null;

        if (Json.Leer(Texto(entrada), "modinfo.json") is not JsonObject info)
            throw new ErrorDeGeneracion("modinfo.json: no es un objeto.");
        string modid = Json.Texto(Json.Prop(info, "modid"))
                       ?? throw new ErrorDeGeneracion("modinfo.json: falta modid.");
        string version = Json.Texto(Json.Prop(info, "version"))
                         ?? throw new ErrorDeGeneracion("modinfo.json: falta version.");
        string? juego = Json.Prop(info, "dependencies") is JsonObject dependencias
            ? Json.Texto(Json.Prop(dependencias, "game"))
            : null;
        return (modid, version, juego);
    }

    // Un zip armado en Windows con una herramienta descuidada puede traer '\' en los nombres.
    private static string Nombre(ZipArchiveEntry entrada) => entrada.FullName.Replace('\\', '/');

    private static string Texto(ZipArchiveEntry entrada)
    {
        using var lector = new StreamReader(entrada.Open());
        return lector.ReadToEnd();
    }

    // "1.9.6" < "1.10.0". Lo que no sea numérico (un sufijo -rc.1) solo desempata.
    private static (Version, string) ClaveDeVersion(string version)
    {
        string numerica = version.Split('-', '+')[0];
        return (Version.TryParse(numerica, out Version? v) ? v : new Version(0, 0), version);
    }
}
