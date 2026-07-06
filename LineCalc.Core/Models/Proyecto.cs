using System.Text.Json;
using System.Text.Json.Serialization;

namespace LineCalc.Core.Models
{
    /// <summary>Datos de cabecera del proyecto para la memoria técnica.</summary>
    public class DatosProyecto
    {
        public string Nombre { get; set; } = "Nuevo Proyecto";
        public string Cliente { get; set; } = string.Empty;
        public string Obra { get; set; } = string.Empty;
        public string Localidad { get; set; } = string.Empty;
        public string Proyectista { get; set; } = string.Empty;
        public string Matricula { get; set; } = string.Empty;
        public DateTime Fecha { get; set; } = DateTime.Today;
        public string Observaciones { get; set; } = string.Empty;
    }

    /// <summary>
    /// Proyecto completo: datos de cabecera, parámetros de línea, transformadores y catálogo de conductores.
    /// Es la unidad que se guarda y abre en disco (JSON).
    /// </summary>
    public class Proyecto
    {
        public DatosProyecto Datos { get; set; } = new();
        public double TensionLineaV { get; set; } = 13200;
        public double PotenciaCcRedMva { get; set; } = 100;
        public double CostoKwh { get; set; } = 0.12;
        public string ConductorSeleccionado { get; set; } = "AAAC 35mm²";
        public List<Transformador> Transformadores { get; set; } = new();
        public List<Conductor> CatalogoConductores { get; set; } = Conductor.CatalogoPorDefecto();
        public List<Material> CatalogoMateriales { get; set; } = Calculators.ComputoCalculator.CatalogoBase();
        public Presupuesto Presupuesto { get; set; } = new();

        /// <summary>Traza geométrica de la línea (canvas CAD). Fuente de verdad de longitudes y distancias.</summary>
        public RedGeometrica Red { get; set; } = new();

        private static readonly JsonSerializerOptions _opciones = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public void GuardarEn(string ruta)
            => File.WriteAllText(ruta, JsonSerializer.Serialize(this, _opciones));

        public static Proyecto Abrir(string ruta)
            => JsonSerializer.Deserialize<Proyecto>(File.ReadAllText(ruta), _opciones) ?? new Proyecto();

        /// <summary>Conductor actualmente seleccionado dentro del catálogo del proyecto.</summary>
        public Conductor ConductorActivo()
            => CatalogoConductores.FirstOrDefault(c => c.Nombre == ConductorSeleccionado)
               ?? CatalogoConductores.FirstOrDefault()
               ?? Conductor.AAAC_35;

        /// <summary>¿La traza geométrica tiene contenido utilizable (al menos un tramo)?</summary>
        public bool TieneRed => Red.Tramos.Count > 0 && Red.Nodos.Count > 1;

        /// <summary>
        /// Si la traza tiene contenido, sincroniza la DistanciaKm de cada transformador con su
        /// posición sobre la línea. Así los cálculos (caída, materiales) usan lo dibujado en el canvas.
        /// </summary>
        public void SincronizarDesdeRed()
        {
            if (!TieneRed) return;
            new Calculators.RedCalculator(Red, ConductorActivo(), TensionLineaV)
                .SincronizarDistancias(Transformadores);
        }
    }
}
