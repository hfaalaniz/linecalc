using LineCalc.Core.Export;
using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    /// <summary>
    /// Genera el cómputo métrico de materiales de forma automática a partir de los resultados
    /// de cálculo del proyecto (conductor por km, postes por vano regla, aisladores, morsetería,
    /// fusibles seleccionados, transformadores y puesta a tierra). Los ítems quedan marcados como
    /// "auto" y pueden editarse o completarse manualmente en la UI.
    /// </summary>
    public class ComputoCalculator
    {
        /// <summary>Catálogo base de materiales para líneas MT/BT (precios de referencia, ajustar a la lista vigente).</summary>
        public static List<Material> CatalogoBase() => new()
        {
            new() { Codigo = "COND-AL",  Descripcion = "Conductor de aluminio/aleación (según cálculo)", Rubro = RubroMaterial.Conductores,   Unidad = "km", PrecioUnitario = 2500 },
            new() { Codigo = "POSTE-HA", Descripcion = "Poste de hormigón armado 12m/700kg",             Rubro = RubroMaterial.Postes,         Unidad = "u",  PrecioUnitario = 350 },
            new() { Codigo = "CRUCETA", Descripcion = "Cruceta de acero galvanizado L=1,50m",            Rubro = RubroMaterial.Crucetas,       Unidad = "u",  PrecioUnitario = 45 },
            new() { Codigo = "AISL-PIN", Descripcion = "Aislador de porcelana tipo pin MT",              Rubro = RubroMaterial.Aisladores,     Unidad = "u",  PrecioUnitario = 12 },
            new() { Codigo = "AISL-SUSP",Descripcion = "Aislador de suspensión (cadena)",                Rubro = RubroMaterial.Aisladores,     Unidad = "u",  PrecioUnitario = 18 },
            new() { Codigo = "MORSA",    Descripcion = "Morsetería y vínculos (juego por poste)",        Rubro = RubroMaterial.Morseteria,     Unidad = "u",  PrecioUnitario = 25 },
            new() { Codigo = "FUS-XS",   Descripcion = "Seccionador fusible tipo XS (cut-out) + fusible",Rubro = RubroMaterial.Protecciones,   Unidad = "u",  PrecioUnitario = 90 },
            new() { Codigo = "DESC-ZNO", Descripcion = "Descargador de sobretensión ZnO MT",             Rubro = RubroMaterial.Protecciones,   Unidad = "u",  PrecioUnitario = 60 },
            new() { Codigo = "TRAFO",    Descripcion = "Transformador de distribución MT/BT",            Rubro = RubroMaterial.Transformadores,Unidad = "u",  PrecioUnitario = 3500 },
            // Estructuras de montaje según el tipo de subestación
            new() { Codigo = "SE-PLAT",  Descripcion = "Plataforma/soporte de trafo sobre poste (S.E. aérea)", Rubro = RubroMaterial.Accesorios, Unidad = "u", PrecioUnitario = 280 },
            new() { Codigo = "SE-BASE",  Descripcion = "Base civil + plataforma a nivel (S.E. a nivel)",  Rubro = RubroMaterial.Accesorios,     Unidad = "u",  PrecioUnitario = 900 },
            new() { Codigo = "SE-CABINA",Descripcion = "Cabina/sala + celdas MT (S.E. interior)",        Rubro = RubroMaterial.Accesorios,     Unidad = "u",  PrecioUnitario = 4200 },
            new() { Codigo = "SE-MALLA", Descripcion = "Malla de puesta a tierra de subestación",        Rubro = RubroMaterial.PuestaTierra,   Unidad = "u",  PrecioUnitario = 350 },
            new() { Codigo = "JABAL",    Descripcion = "Jabalina de PAT 1,5m + conexión",                Rubro = RubroMaterial.PuestaTierra,   Unidad = "u",  PrecioUnitario = 22 },
            new() { Codigo = "CABLE-PAT",Descripcion = "Cable de puesta a tierra Cu 25mm²",              Rubro = RubroMaterial.PuestaTierra,   Unidad = "m",  PrecioUnitario = 6 },
            new() { Codigo = "MO-TEND",  Descripcion = "Mano de obra tendido y montaje",                 Rubro = RubroMaterial.ManoDeObra,     Unidad = "km", PrecioUnitario = 1800 },
            new() { Codigo = "MO-TRAFO", Descripcion = "Mano de obra montaje de subestación aérea",      Rubro = RubroMaterial.ManoDeObra,     Unidad = "u",  PrecioUnitario = 500 },
        };

        private readonly List<Material> _catalogo;

        public ComputoCalculator(List<Material>? catalogo = null)
            => _catalogo = catalogo ?? CatalogoBase();

        private Material? Buscar(string codigo) => _catalogo.FirstOrDefault(m => m.Codigo == codigo);

        /// <param name="vanoReglaM">Vano regla usado para estimar la cantidad de postes.</param>
        /// <param name="jabalinasPorTrafo">Jabalinas de PAT por subestación (según resistividad del suelo).</param>
        public List<ItemComputo> Generar(ResultadosProyecto r, double vanoReglaM = 100, int jabalinasPorTrafo = 3)
        {
            var items = new List<ItemComputo>();
            void Add(string codigo, double cantidad, string? descripcionCustom = null)
            {
                var m = Buscar(codigo);
                if (m == null || cantidad <= 0) return;
                var item = ItemComputo.Desde(m, Math.Round(cantidad, 2), "auto");
                if (descripcionCustom != null) item.Descripcion = descripcionCustom;
                items.Add(item);
            }

            int nTrafos = r.Proyecto.Transformadores.Count;

            // Si hay traza geométrica, el cómputo usa la geometría real (postes = nodos, longitud = traza).
            double longitudKm;
            int nPostes, nEstructuraRetencion;
            if (r.Proyecto.TieneRed)
            {
                var red = r.Proyecto.Red;
                longitudKm = red.LongitudTotalM() / 1000.0;
                nPostes = red.Nodos.Count;
                // Postes de ángulo/retención/terminal llevan cadenas de retención (aisladores de suspensión)
                nEstructuraRetencion = red.Nodos.Count(n =>
                    n.Tipo is TipoNodo.Angulo or TipoNodo.Retencion or TipoNodo.Terminal or TipoNodo.Alimentacion);
            }
            else
            {
                longitudKm = r.LongitudTotalKm;
                // Cantidad de postes = longitud / vano regla, redondeado hacia arriba + 1 (extremo)
                nPostes = longitudKm > 0 && vanoReglaM > 0
                    ? (int)Math.Ceiling(longitudKm * 1000 / vanoReglaM) + 1 : 0;
                nEstructuraRetencion = nTrafos + 2; // extremos + trafos (estimación)
            }
            int nSuspension = Math.Max(0, nPostes - nEstructuraRetencion);

            // --- Conductor: suma de (longitud de tramo × n° de conductores) si hay red; si no, 3 fases ---
            if (r.Proyecto.TieneRed)
            {
                double kmConductor = r.Proyecto.Red.Tramos
                    .Sum(t => (r.Proyecto.Red.LongitudTramoM(t) / 1000.0) * t.NumeroConductores);
                Add("COND-AL", kmConductor, $"Conductor {r.Conductor.Nombre} (según disposición por tramo)");
            }
            else
            {
                Add("COND-AL", longitudKm * 3, $"Conductor {r.Conductor.Nombre} — 3 fases");
            }

            // --- Estructuras ---
            Add("POSTE-HA", nPostes);
            Add("CRUCETA", nPostes);
            Add("MORSA", nPostes);
            // Aisladores pin (3/poste) en suspensión; cadenas de retención (3/poste) en ángulos y extremos
            Add("AISL-PIN", nSuspension * 3);
            Add("AISL-SUSP", nEstructuraRetencion * 3);

            // --- Protecciones: 1 cut-out por fase por trafo (3) + descargadores ---
            Add("FUS-XS", nTrafos * 3);
            Add("DESC-ZNO", nTrafos * 3);

            // --- Transformadores ---
            Add("TRAFO", nTrafos);

            // --- Estructuras de subestación según el tipo constructivo de cada trafo ---
            var trafos = r.Proyecto.Transformadores;
            int nAereas   = trafos.Count(t => t.TipoSubestacion == TipoSubestacion.Aerea);
            int nANivel   = trafos.Count(t => t.TipoSubestacion == TipoSubestacion.ANivel);
            int nInterior = trafos.Count(t => t.TipoSubestacion == TipoSubestacion.Interior);
            Add("SE-PLAT", nAereas);
            Add("SE-BASE", nANivel);
            Add("SE-CABINA", nInterior);
            // Las subestaciones a nivel e interior llevan malla de PAT (mayor exigencia de tierra)
            Add("SE-MALLA", nANivel + nInterior);

            // --- Puesta a tierra: jabalinas por trafo + cable ---
            Add("JABAL", nTrafos * jabalinasPorTrafo);
            Add("CABLE-PAT", nTrafos * jabalinasPorTrafo * 5);  // ~5 m de cable por jabalina

            // --- Mano de obra ---
            Add("MO-TEND", longitudKm);
            // Mano de obra de subestación ponderada por el tipo constructivo:
            // aérea = 1 unidad, a nivel = 1.6 (obra civil/plataforma), interior = 2.5 (sala).
            double moSubestaciones = r.Proyecto.Transformadores.Sum(t => t.TipoSubestacion switch
            {
                TipoSubestacion.ANivel => 1.6,
                TipoSubestacion.Interior => 2.5,
                _ => 1.0
            });
            Add("MO-TRAFO", moSubestaciones);

            return items;
        }
    }
}
