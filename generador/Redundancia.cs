using System.Text.Json.Nodes;

namespace WoolForAll.Generador;

// Wool ya trae, para algunas prendas, dos recetas: una para todas las clases y otra más
// barata para el Sastre (las calzas tejidas y las velas, en Wool 1.9.6). Copiar la del
// Sastre con el costo aumentado daría una tercera receta que no le sirve a nadie: sale más
// cara que la que cualquier clase ya puede usar.
internal static class Redundancia
{
    // La receta de Wool, sin requisito de clase, que produce lo mismo que la candidata con
    // los mismos materiales; null si no hay ninguna.
    //
    // "Los mismos materiales" es a propósito más estricto que "la misma salida": si la otra
    // receta parte de materiales distintos, la del Sastre es otro camino para llegar a la
    // prenda y sí vale la pena abrirlo a todas las clases.
    public static RecetaOrigen? RecetaParaTodos(RecetaOrigen candidata, ModWool wool)
    {
        if (Descripcion(candidata.Json) is not var (salida, materiales)) return null;

        foreach (ArchivoWool archivo in wool.Archivos)
        {
            for (int i = 0; i < archivo.Recetas.Count; i++)
            {
                JsonObject otra = archivo.Recetas[i];
                if (ReferenceEquals(otra, candidata.Json)) continue;
                if (Receta.Rasgo(otra) is not null || !Receta.Habilitada(otra)) continue;
                if (Descripcion(otra) is not var (otraSalida, otrosMateriales)) continue;
                if (otraSalida == salida && otrosMateriales.SetEquals(materiales))
                    return new RecetaOrigen(archivo.Relativo, i, otra);
            }
        }
        return null;
    }

    // Código de la salida y códigos de lo que la receta consume (las herramientas no
    // cuentan). null si a la receta le falta algo: acá se mira todo Wool, no solo las
    // recetas que se copian, y una receta rota de otro tipo no es asunto de este generador.
    private static (string Salida, HashSet<string> Materiales)? Descripcion(JsonObject receta)
    {
        if (Json.Prop(receta, "output") is not JsonObject salida || Receta.Codigo(salida) is not string codigoDeSalida) return null;
        if (Json.Texto(Json.Prop(receta, "ingredientPattern")) is not string patron) return null;
        if (Json.Prop(receta, "ingredients") is not JsonObject ingredientes) return null;

        var materiales = new HashSet<string>();
        foreach (var (_, clave) in Receta.Casillas(patron))
        {
            if (ingredientes[clave] is not JsonObject ingrediente) return null;
            if (Receta.EsHerramienta(ingrediente)) continue;
            materiales.Add(Receta.Codigo(ingrediente) ?? Json.EnLinea(ingrediente));
        }
        return (codigoDeSalida, materiales);
    }
}
