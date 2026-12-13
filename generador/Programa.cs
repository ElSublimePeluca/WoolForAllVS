using System.Text;
using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

internal static class Programa
{
    private const string Ayuda = """
        Uso: dotnet run --project generador -- [zip de Wool & More] [opciones]

          zip de Wool & More        Si se omite, se usa el instalado en la carpeta Mods del juego.
          --salida <carpeta>        Dónde escribir. Por defecto, out/ en la raíz del proyecto.
          --actualizar-referencia   Reescribe generador/referencia.tsv con los costos de esta corrida.
          -h, --ayuda               Muestra esta ayuda.

        Escribe <salida>/Mods/woolforall/ (la carpeta del mod) y <salida>/woolforall_<versión>.zip.
        Si los costos no coinciden con generador/referencia.tsv, no escribe nada.
        """;

    public static int Main(string[] args)
    {
        try
        {
            return Correr(args);
        }
        catch (ErrorDeGeneracion e)
        {
            Console.Error.WriteLine($"ERROR: {e.Message}");
            return 1;
        }
    }

    private static int Correr(string[] args)
    {
        string? zipDeWool = null;
        string? salida = null;
        bool actualizarReferencia = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h" or "--ayuda" or "--help":
                    Console.WriteLine(Ayuda);
                    return 0;
                case "--actualizar-referencia":
                    actualizarReferencia = true;
                    break;
                case "--salida":
                    if (++i >= args.Length) throw new ErrorDeGeneracion("--salida necesita una carpeta.");
                    salida = args[i];
                    break;
                case var opcion when opcion.StartsWith('-'):
                    throw new ErrorDeGeneracion($"Opción desconocida: {opcion}. Ver --ayuda.");
                default:
                    if (zipDeWool is not null) throw new ErrorDeGeneracion("Se pasó más de un zip.");
                    zipDeWool = args[i];
                    break;
            }
        }

        string raiz = BuscarRaiz();
        salida = Path.GetFullPath(salida ?? Path.Combine(raiz, "out"));
        ModWool wool = LectorWool.Leer(Path.GetFullPath(zipDeWool ?? LectorWool.Buscar()));
        Console.WriteLine($"Wool & More {wool.Version}  ({wool.RutaZip})");

        // ---- Qué recetas se copian -------------------------------------------------------
        var candidatas = new List<RecetaOrigen>();
        foreach (ArchivoWool archivo in wool.Archivos)
            for (int i = 0; i < archivo.Recetas.Count; i++)
                if (Receta.Rasgo(archivo.Recetas[i]) == Config.Rasgo && Receta.Habilitada(archivo.Recetas[i]))
                    candidatas.Add(new RecetaOrigen(archivo.Relativo, i, archivo.Recetas[i]));
        Console.WriteLine($"Recetas de '{Config.Rasgo}': {candidatas.Count}");

        foreach (var (archivo, indice) in Config.Excluir)
        {
            if (candidatas.RemoveAll(c => c.Archivo == archivo && c.Indice == indice) == 0)
                throw new ErrorDeGeneracion(
                    $"Config.Excluir nombra {archivo} #{indice}, que en esta versión de Wool no es una receta " +
                    $"de '{Config.Rasgo}'. Revisar la lista: las posiciones pueden haberse corrido.");
            Console.WriteLine($"  - {archivo} #{indice}: excluida en Config.Excluir");
        }

        // Las que Wool ya ofrece a todas las clases con los mismos materiales. Copiarlas
        // sería agregar una tercera receta, más cara que la que ya puede usar cualquiera.
        if (Config.OmitirLasQueYaSonParaTodos)
        {
            foreach (RecetaOrigen candidata in candidatas.ToList())
            {
                if (Redundancia.RecetaParaTodos(candidata, wool) is not RecetaOrigen otra) continue;
                candidatas.Remove(candidata);
                Console.WriteLine(
                    $"  - {candidata.Id}: omitida, cualquier clase ya puede hacer " +
                    $"{Receta.Codigo(Receta.Salida(candidata.Json, candidata.Id))} con la receta #{otra.Indice}" +
                    (otra.Archivo == candidata.Archivo ? "" : $" de {otra.Archivo}"));
            }
        }

        if (candidatas.Count == 0)
            throw new ErrorDeGeneracion($"Wool {wool.Version} no tiene recetas de '{Config.Rasgo}' para copiar.");

        // ---- Transformar, y validar lo que se va a escribir -------------------------------
        var avisos = new List<string>();
        var filas = new List<Fila>();
        var archivosDelMod = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (IGrouping<string, RecetaOrigen> grupo in candidatas.GroupBy(c => c.Archivo))
        {
            ArchivoWool archivo = wool.Archivos.First(a => a.Relativo == grupo.Key);
            List<RecetaOrigen> origenes = grupo.ToList();
            var reglas = new List<Regla>();
            var nuevas = new List<JsonObject>();
            foreach (RecetaOrigen origen in origenes)
            {
                nuevas.Add(Transformador.Transformar(origen, out Regla regla, avisos));
                reglas.Add(regla);
            }

            // Se valida lo que quedó en el texto, no los objetos en memoria.
            string texto = Json.EscribirArchivo(nuevas, archivo.EsArreglo);
            List<JsonObject> releidas = Json.Leer(texto, grupo.Key) switch
            {
                JsonArray arreglo => arreglo.Select(nodo => (JsonObject)nodo!).ToList(),
                JsonObject receta => [receta],
                _ => throw new InvalidOperationException($"{grupo.Key}: el escritor produjo algo que no es una receta."),
            };
            if (releidas.Count != origenes.Count)
                throw new InvalidOperationException($"{grupo.Key}: se escribieron {releidas.Count} recetas en vez de {origenes.Count}.");

            for (int i = 0; i < origenes.Count; i++)
            {
                Validador.Validar(origenes[i], releidas[i]);
                filas.Add(Transformador.Fila(origenes[i], reglas[i], releidas[i]));
            }
            archivosDelMod[$"assets/{Config.ModId}/recipes/grid/{archivo.Relativo}"] = Encoding.UTF8.GetBytes(texto);
        }

        foreach (string aviso in avisos) Console.WriteLine($"AVISO: {aviso}");
        Console.WriteLine(
            $"  = {filas.Count} copiadas " +
            $"(A: {filas.Count(f => f.Regla == Regla.A)}, B: {filas.Count(f => f.Regla == Regla.B)}, C: {filas.Count(f => f.Regla == Regla.C)})");

        // ---- Referencia de costos ----------------------------------------------------------
        string rutaReferencia = Path.Combine(raiz, "generador", "referencia.tsv");
        List<string> diferencias = File.Exists(rutaReferencia)
            ? Referencia.Comparar(File.ReadAllText(rutaReferencia), filas)
            : [];
        if (diferencias.Count > 0)
        {
            Console.WriteLine("Diferencias con generador/referencia.tsv:");
            foreach (string diferencia in diferencias) Console.WriteLine(diferencia);
        }

        if (actualizarReferencia)
        {
            File.WriteAllText(rutaReferencia, Referencia.Texto(filas));
            Console.WriteLine($"Referencia: actualizada ({filas.Count} filas). Revisar el diff antes de publicar.");
        }
        else if (!File.Exists(rutaReferencia))
        {
            throw new ErrorDeGeneracion(
                "No existe generador/referencia.tsv. Correr con --actualizar-referencia para crearla. No se escribió nada.");
        }
        else if (diferencias.Count > 0)
        {
            throw new ErrorDeGeneracion(
                "Los costos no coinciden con generador/referencia.tsv. Si el cambio es el esperado (Wool se " +
                "actualizó o se tocó Config.cs), volver a correr con --actualizar-referencia y revisar el diff. " +
                "No se escribió nada.");
        }
        else
        {
            Console.WriteLine($"Referencia: coincide ({filas.Count} filas).");
        }

        // ---- Lo que acompaña a las recetas -------------------------------------------------
        archivosDelMod["modinfo.json"] = Encoding.UTF8.GetBytes(Salida.ModInfo(wool));

        string licencia = Path.Combine(raiz, "LICENSE");
        if (!File.Exists(licencia))
            throw new ErrorDeGeneracion(
                "Falta LICENSE en la raíz del proyecto. Las recetas derivan de Wool & More (GPL-3.0) y el mod " +
                "tiene que distribuirse con el texto de la licencia.");
        archivosDelMod["LICENSE"] = File.ReadAllBytes(licencia);

        // generador/estatico/ va tal cual a la raíz del mod (el README con los créditos).
        // No hay modicon.png a propósito: el juego muestra su ícono genérico.
        string estatico = Path.Combine(raiz, "generador", "estatico");
        if (Directory.Exists(estatico))
        {
            foreach (string ruta in Directory.EnumerateFiles(estatico, "*", SearchOption.AllDirectories))
            {
                string relativo = Path.GetRelativePath(estatico, ruta).Replace(Path.DirectorySeparatorChar, '/');
                if (archivosDelMod.ContainsKey(relativo))
                    throw new ErrorDeGeneracion($"generador/estatico/{relativo} pisa un archivo que escribe el generador.");

                bool esTexto = relativo.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                               || relativo.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
                archivosDelMod[relativo] = esTexto
                    ? Encoding.UTF8.GetBytes(File.ReadAllText(ruta)
                        .Replace("{{version}}", Config.ModVersion)
                        .Replace("{{fecha}}", Config.ModFecha)
                        .Replace("{{sitio}}", Config.ModSitio)
                        .Replace("{{wool}}", wool.Version))
                    : File.ReadAllBytes(ruta);
            }
        }

        // ---- Escribir ------------------------------------------------------------------------
        string carpetaDelMod = Path.Combine(salida, "Mods", Config.ModId);
        string rutaZip = Path.Combine(salida, $"{Config.ModId}_{Config.ModVersion}.zip");
        Salida.EscribirCarpeta(carpetaDelMod, archivosDelMod);
        Salida.EscribirZip(rutaZip, archivosDelMod);

        Console.WriteLine($"Mod:  {carpetaDelMod}  ({archivosDelMod.Count} archivos)");
        Console.WriteLine($"Zip:  {rutaZip}");
        return 0;
    }

    // La carpeta que contiene generador/generador.csproj, buscada hacia arriba desde el
    // ejecutable (que con "dotnet run" queda en generador/bin/...) y desde donde se corre.
    private static string BuscarRaiz()
    {
        foreach (string inicio in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (DirectoryInfo? carpeta = new(inicio); carpeta is not null; carpeta = carpeta.Parent)
                if (File.Exists(Path.Combine(carpeta.FullName, "generador", "generador.csproj")))
                    return carpeta.FullName;

        throw new ErrorDeGeneracion(
            "No se encontró la raíz del proyecto (la carpeta que contiene generador/generador.csproj).");
    }
}
