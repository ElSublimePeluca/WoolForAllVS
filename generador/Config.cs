namespace WoolForAll.Generador;

// Todo lo que se puede querer cambiar sin tocar la lógica: qué recetas se copian, cuánto
// más cuestan y cómo se llama el mod que sale. Después de cambiar algo de acá hay que
// correr el generador con --actualizar-referencia y revisar el diff de referencia.tsv.
internal static class Config
{
    // ---- Qué recetas se copian -------------------------------------------------------

    // Rasgo de clase que tienen las recetas de Wool que se copian. "clothier" es el del
    // Sastre. Quedan afuera las de hardy (minero), bowyer (cazador) e improviser.
    public const string Rasgo = "clothier";

    // Recetas del Sastre que NO se copian: archivo relativo a recipes/grid/ y posición
    // dentro del arreglo, contando desde 0.
    //
    // cloth/woolcloth.json #0 es el atajo de la tela de lana (4 hilos + palo). Cualquier
    // clase ya llega a la misma tela en dos pasos y al mismo costo (4 hilos -> bloque de
    // lana, bloque + palo -> tela), así que una copia más cara no le sirve a nadie.
    public static readonly (string Archivo, int Indice)[] Excluir =
    [
        ("cloth/woolcloth.json", 0),
    ];

    // Además se omite sola cualquier receta del Sastre para la que Wool ya tenga otra, sin
    // requisito de clase, que da lo mismo con los mismos materiales (ver Redundancia.cs).
    // En Wool 1.9.6 son las cuatro calzas tejidas y las dos velas: la copia saldría más
    // cara que la receta que cualquier clase ya puede usar. Con false se copian igual.
    public const bool OmitirLasQueYaSonParaTodos = true;

    // ---- Regla de costo ---------------------------------------------------------------
    //
    //   A  La receta lleva kit de costura: solo el kit se multiplica.
    //   B  No lleva kit: cada ingrediente pasa a ceil(total x MultiplicadorSinKit).
    //   C  La receta FABRICA el kit de costura: sus materiales se multiplican.
    //
    // En las tres quedan igual las herramientas (isTool) y los CodigosFijos.

    public const string CodigoKit = "game:sewingkit";

    public const decimal MultiplicadorKit = 2m;
    public const decimal MultiplicadorSinKit = 1.5m;
    public const decimal MultiplicadorKitDeCostura = 2m;

    // Materiales estructurales: nunca se multiplican. El * vale por cualquier texto.
    public static readonly string[] CodigosFijos =
    [
        "game:stick",
        "game:plank-*",
        "game:supportbeam-*",
    ];

    // ---- El mod que se escribe --------------------------------------------------------

    public const string ModId = "woolforall";
    public const string ModNombre = "Wool for All";
    public const string ModVersion = "1.0.0";

    // Fecha del release. Va al README del zip: la GPL pide que una obra modificada diga
    // que lo es y desde cuándo. Se cambia junto con ModVersion.
    public const string ModFecha = "2026-12-12";
    public const string ModDescripcion =
        "Pricier versions of Wool & More's Tailor-exclusive recipes for every class. " +
        "Does not patch existing recipes.";
    public static readonly string[] ModAutores = ["ElSublimePeluca"];
    public const string ModSitio = "https://github.com/ElSublimePeluca/WoolForAllVS";

    // Versión mínima del juego si el modinfo de Wool no la declara.
    public const string JuegoPorDefecto = "1.22.0";

    // ---- De dónde se lee ---------------------------------------------------------------

    public const string ModIdWool = "wool";
    public const string CarpetaRecetasWool = "assets/wool/recipes/grid/";
}
