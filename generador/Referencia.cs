namespace WoolForAll.Generador;

// referencia.tsv: el costo de cada receta, antes y después, tal como quedó la última vez
// que alguien lo revisó. Una corrida normal solo compara contra ese archivo y, si algo
// difiere, no escribe nada: así un cambio en Wool o en Config.cs no pasa sin que se vea.
// Es el mismo mecanismo que una baseline de API: se actualiza a propósito y se revisa el diff.
//
// Sin comentarios ni filas de otro ancho: GitHub muestra un .tsv como tabla solo si todas
// las filas tienen las mismas columnas.
internal static class Referencia
{
    private const string Encabezado = "archivo\tn\tsalida\tregla\tsastre\twoolforall\therramienta";

    public static string Texto(IEnumerable<Fila> filas) =>
        Encabezado + "\n" + string.Concat(filas.Select(f => Linea(f) + "\n"));

    private static string Linea(Fila f) =>
        string.Join('\t', f.Archivo, f.Indice, f.Salida, f.Regla, f.Sastre, f.WoolForAll, f.Herramienta);

    // Diferencias entre la referencia guardada y lo que salió ahora; vacío si coinciden.
    public static List<string> Comparar(string textoGuardado, IReadOnlyList<Fila> filas)
    {
        var guardadas = new Dictionary<string, string>();
        var orden = new List<string>();
        foreach (string linea in textoGuardado.Split('\n').Select(l => l.TrimEnd('\r')).Skip(1))
        {
            if (linea.Length == 0) continue;
            string id = Id(linea);
            guardadas[id] = linea;
            orden.Add(id);
        }

        var diferencias = new List<string>();
        var vistas = new HashSet<string>();
        foreach (Fila fila in filas)
        {
            string linea = Linea(fila);
            string id = Id(linea);
            vistas.Add(id);
            if (!guardadas.TryGetValue(id, out string? guardada))
            {
                diferencias.Add($"  + nueva     {Legible(linea)}");
            }
            else if (guardada != linea)
            {
                diferencias.Add($"  ~ antes     {Legible(guardada)}");
                diferencias.Add($"    ahora     {Legible(linea)}");
            }
        }

        foreach (string id in orden.Where(id => !vistas.Contains(id)))
            diferencias.Add($"  - ya no está {Legible(guardadas[id])}");
        return diferencias;
    }

    private static string Id(string linea)
    {
        string[] columnas = linea.Split('\t');
        return columnas.Length >= 2 ? $"{columnas[0]} #{columnas[1]}" : linea;
    }

    private static string Legible(string linea)
    {
        string[] c = linea.Split('\t');
        return c.Length == 7 ? $"{c[0]} #{c[1]} [{c[3]}] {c[2]}: {c[4]}  =>  {c[5]}  (herramienta: {c[6]})" : linea;
    }
}
