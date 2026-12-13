# Wool for All

Mod de contenido para [Vintage Story](https://www.vintagestory.at/) 1.22+. Hace con [Wool & More](https://mods.vintagestory.at/wool) lo mismo que [Tailoring for All](https://mods.vintagestory.at/tailoringforallforked) hace con el juego base: agrega **copias de las recetas exclusivas del Sastre, sin el requisito de clase y más caras**. El Sastre conserva su ventaja (gasta menos) y cualquier otra clase puede fabricar las prendas de lana.

Pensado para mundos que juegan con las clases activadas pero no tienen un Sastre a mano.

- **No parchea nada.** No toca las recetas de Wool ni las del juego: solo agrega 55 recetas nuevas. Se puede sumar a un mundo existente y sacar cuando quieras.
- **El Sastre no pierde nada.** Sus recetas siguen ahí, igual de baratas. Si deja en la mesa más materiales de los que pide su receta (un stack entero de kits, por ejemplo), el juego igual le cobra la suya: prueba primero las recetas de Wool, porque este mod lo declara como dependencia y carga después.
- **En el manual** cada prenda alterna entre las dos recetas. La del Sastre lleva abajo el aviso de que requiere su rasgo; la nueva no lleva ninguno.

## Cuánto cuesta

El criterio es el de Tailoring for All: quien no es Sastre paga **un kit de costura extra** por cada prenda cosida. Lo que no lleva kit sube un 50 %, para que también cueste más.

| Regla | Qué recetas | Qué cambia |
|---|---|---|
| **A** | Llevan kit de costura (40) | Solo el kit se duplica: 1 → 2. Tela, hilo y todo lo demás quedan igual. |
| **B** | No llevan kit (14): suéteres, bufandas, la manta de silla cálida, las prendas de cazador y de barbero cirujano | Cada ingrediente pasa a `ceil(total × 1,5)`. |
| **C** | El kit de costura de hilo de lana (1) | El hilo se duplica: 4 → 8, igual que el kit de cuerda de lino en Tailoring for All. |

Nunca se multiplican las herramientas (aguja de punto, tijeras, cuchillo: solo pierden durabilidad) ni los materiales estructurales (palos, tablas, vigas).

| Prenda | Regla | Sastre (Wool & More) | Wool for All |
|---|---|---|---|
| Camisa pastoral | A | 4 tela de lana + 1 kit | 4 tela de lana + **2 kits** |
| Abrigo de juglar | A | 16 tela roja oscura + 1 hilo azul + 1 kit | 16 tela + 1 hilo + **2 kits** |
| Chal estampado de halcón | A | 3 hilos de lana (gris, negro, blanco) + 1 kit (+ aguja) | 3 hilos + **2 kits** (+ aguja) |
| Suéter marrón | B | 21 hilo de lana marrón (+ aguja) | **32** hilo de lana marrón (+ aguja) |
| Túnica de cazador | B | 2 tela marrón, 1 hilo de lana, 4 cuerda de lino, 2 pieles medianas | **3, 2, 6, 3** |
| Kit de costura de lana | C | 4 hilo de lana + 1 palo | **8** hilo de lana + 1 palo |

La lista completa, receta por receta, está en [`generador/referencia.tsv`](generador/referencia.tsv) (GitHub la muestra como tabla).

El patrón de cada receta es el mismo que el del Sastre; lo que sube es la cantidad que pide cada casilla. En la regla B el total no siempre se reparte parejo, así que algunas casillas del mismo material piden una unidad más que otras (en el suéter marrón, las dos casillas de arriba piden 4 hilos y las tres del medio, 5). El manual muestra la cantidad exacta de cada casilla.

## Qué no copia

- **Las calzas tejidas y las aspas de molino.** Wool & More ya trae para esas una receta para todas las clases, más barata de lo que saldría la copia.
- **El atajo de la tela de lana** (4 hilos + palo). Cualquier clase llega a la misma tela, al mismo costo, en dos pasos: 4 hilos → bloque de lana, y bloque + palo → tela.
- **Las recetas exclusivas de otras clases:** el conjunto de minero (rasgo Resistente), las versiones de cazador de la túnica y el abrigo (Arquero) y la faja de malhechor (Improvisador).
- **La compatibilidad con Tailor's Delight** que trae Wool.

## Requisitos e instalación

- Vintage Story **1.22.0** o posterior.
- **Wool & More 1.9.6** o posterior (que a su vez pide ShearLib).

Bajá el zip de [Releases](https://github.com/ElSublimePeluca/WoolForAllVS/releases) o de la [Mod DB](https://mods.vintagestory.at/woolforall) y copialo, sin descomprimir, a la carpeta `Mods` del juego (`~/.config/VintagestoryData/Mods/` en Linux, `%appdata%/VintagestoryData/Mods/` en Windows). En multijugador lo necesitan el servidor y los clientes, como cualquier mod de contenido.

Si el mundo tiene desactivada la opción **Recetas exclusivas de clases**, este mod no hace falta: el juego ya le saca el requisito a todas las recetas, las de Wool incluidas.

## Cómo está hecho

Las recetas no están escritas a mano. Las produce [`generador/`](generador), un programa de consola en C# (.NET 10) que lee el zip de Wool & More, se queda con las recetas que piden el rasgo `clothier` y escribe las copias. Cuando Wool se actualiza se lo vuelve a correr contra el zip nuevo.

```
dotnet run --project generador                        # usa el Wool & More instalado en el juego
dotnet run --project generador -- ruta/a/wool.zip     # o un zip puntual
```

Escribe la carpeta del mod en `out/Mods/woolforall/` y el zip para publicar en `out/woolforall_<versión>.zip`. La carpeta está versionada a propósito: es el contenido del mod, y el diff entre dos corridas muestra qué cambió en Wool.

Antes de escribir nada, el generador valida cada receta contra su original (misma forma, mismo ingrediente en cada casilla, totales según la regla, nada más cambiado) y compara los costos con `generador/referencia.tsv`. Si algo difiere, corta sin tocar la salida. Cuando el cambio es el esperado, porque salió un Wool nuevo o porque se tocó la regla, se acepta a propósito y se revisa el diff:

```
dotnet run --project generador -- --actualizar-referencia
git diff generador/referencia.tsv
```

Lo que se puede querer cambiar está junto en [`generador/Config.cs`](generador/Config.cs): los multiplicadores, los materiales que no se multiplican, qué recetas se excluyen y la versión del mod.

Para probar sin instalar, el juego acepta carpetas de mods extra:

```
Vintagestory --addModPath /ruta/a/WoolForAll/out/Mods
```

### Desde la IDE

Abriendo `WoolForAll.slnx` en Rider o Visual Studio aparecen tres perfiles de ejecución, definidos en [`generador/Properties/launchSettings.json`](generador/Properties/launchSettings.json):

- **Generar** corre el generador.
- **Client** abre el juego con `out/Mods` como carpeta de mods extra.
- **Server** hace lo mismo con el servidor dedicado.

`Client` y `Server` no regeneran nada: cargan lo que haya en `out/Mods`. Después de cambiar algo, primero va `Generar`.

Los dos buscan el juego en la variable de entorno `VINTAGE_STORY` (la carpeta que contiene `Vintagestory.dll`) y, si no está definida, en las rutas por defecto: `%appdata%/Vintagestory` y `~/.local/share/vintagestory`.

## Licencia y créditos

[GPL-3.0](LICENSE).

Las recetas son copias modificadas de las de [Wool & More](https://gitlab.com/codesmiths/vs_wool), de Tels, Phiwa y sus colaboradores, que se distribuye bajo la GPL v3; por eso este mod lleva la misma licencia. No incluye nada más de Wool: ni modelos, ni texturas, ni código.

La idea es la de [Tailoring for All](https://mods.vintagestory.at/tailoringforall), de BluntTongs, y su [fork](https://mods.vintagestory.at/tailoringforallforked) de Rhell_PFG, que hacen lo mismo con las recetas del juego base. Los dos mods se complementan: uno abre las prendas de lino y el otro las de lana.
