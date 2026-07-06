using LineCalc.Core.Calculators;
using LineCalc.Core.Models;

namespace LineCalc.Core.Export
{
    /// <summary>
    /// Agrega todos los resultados de cálculo de un proyecto para alimentar la memoria técnica
    /// (PDF/Excel) sin pasar decenas de parámetros sueltos.
    /// </summary>
    public class ResultadosProyecto
    {
        public Proyecto Proyecto { get; set; } = null!;
        public Conductor Conductor { get; set; } = null!;

        public ResultadoLinea CaidaTension { get; set; } = null!;
        public List<CortocircuitoResultado> Cortocircuito { get; set; } = new();
        public List<ProteccionResultado> Protecciones { get; set; } = new();
        public List<CambioEstadoResultado> CambioEstado { get; set; } = new();
        public List<EvaluacionConductor> SeccionEconomica { get; set; } = new();
        public EvaluacionConductor? Recomendado { get; set; }
        public PerdidasResultado Perdidas { get; set; } = new();

        public double VanoReglaM { get; set; }
        public double TensionTendidoKgMm2 { get; set; }
        public ZonaAEA Zona { get; set; }

        /// <summary>Presupuesto del proyecto (cómputo de materiales + parámetros comerciales).</summary>
        public Presupuesto Presupuesto => Proyecto.Presupuesto;

        public double LongitudTotalKm => Proyecto.Transformadores.Count > 0
            ? Proyecto.Transformadores.Max(t => t.DistanciaKm) : 0;

        /// <summary>Ejecuta todos los cálculos del proyecto y arma el paquete de resultados.</summary>
        public static ResultadosProyecto Calcular(Proyecto proyecto, double vanoReglaM = 100,
            double tensionTendidoKgMm2 = 8, ZonaAEA zona = ZonaAEA.B_SierrasMesetas)
        {
            var conductor = proyecto.ConductorActivo();
            double tension = proyecto.TensionLineaV;
            var trafos = proyecto.Transformadores;

            var caida = new CaidaTensionCalculator(conductor, tension).Calcular(trafos);

            var ccCalc = new CortocircuitoCalculator(conductor, tension, proyecto.PotenciaCcRedMva);
            var cc = ccCalc.Perfil(trafos);

            var protCalc = new ProteccionCalculator(tension);
            var prot = trafos.Select(t => protCalc.Seleccionar(t, ccCalc.Calcular(t.DistanciaKm).CorrienteMonofasicaKa)).ToList();

            double vientoKgM = new SobrecargaCalculator().SobrecargaVientoKgM(conductor, zona);
            var cambio = new CambioEstadoCalculator(conductor, vanoReglaM)
                .Tabla(new EstadoConductor { Nombre = "Tendido", TemperaturaC = 16 }, tensionTendidoKgMm2,
                       CambioEstadoCalculator.EstadosTipicos(vientoKgM));

            var seccionCalc = new SeccionEconomicaCalculator(tension);
            var seccion = seccionCalc.Evaluar(proyecto.CatalogoConductores, trafos, proyecto.CostoKwh);
            var recomendado = seccionCalc.Recomendar(proyecto.CatalogoConductores, trafos, proyecto.CostoKwh);

            var perdidas = new AmpacidadPerdidasCalculator(conductor, tension)
                .PerdidasTotales(caida, costoKwh: proyecto.CostoKwh);

            return new ResultadosProyecto
            {
                Proyecto = proyecto,
                Conductor = conductor,
                CaidaTension = caida,
                Cortocircuito = cc,
                Protecciones = prot,
                CambioEstado = cambio,
                SeccionEconomica = seccion,
                Recomendado = recomendado,
                Perdidas = perdidas,
                VanoReglaM = vanoReglaM,
                TensionTendidoKgMm2 = tensionTendidoKgMm2,
                Zona = zona
            };
        }
    }
}
