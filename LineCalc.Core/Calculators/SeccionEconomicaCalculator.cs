using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    public class EvaluacionConductor
    {
        public Conductor Conductor { get; set; } = null!;
        public double CorrienteMaximaA { get; set; }
        public double CaidaTensionPorcentual { get; set; }
        public bool CumpleCaidaTension { get; set; }
        public bool CumpleAmpacidad { get; set; }
        public double PerdidaEnergiaKwhAnio { get; set; }
        public double CostoPerdidasAnual { get; set; }
        public bool Apto => CumpleCaidaTension && CumpleAmpacidad;
    }

    /// <summary>
    /// Selecciona el conductor óptimo de un catálogo evaluando caída de tensión, ampacidad y
    /// pérdidas económicas. Recomienda el conductor apto con menor costo de pérdidas.
    /// </summary>
    public class SeccionEconomicaCalculator
    {
        private readonly double _tensionLineaV;
        private readonly double _limiteCaidaPorcentual;

        public SeccionEconomicaCalculator(double tensionLineaV, double limiteCaidaPorcentual = 5.0)
        {
            _tensionLineaV = tensionLineaV;
            _limiteCaidaPorcentual = limiteCaidaPorcentual;
        }

        public List<EvaluacionConductor> Evaluar(IEnumerable<Conductor> catalogo, List<Transformador> transformadores,
            double costoKwh = 0.1, double factorPerdidas = 0.3)
        {
            var evaluaciones = new List<EvaluacionConductor>();

            foreach (var conductor in catalogo)
            {
                var caidaCalc = new CaidaTensionCalculator(conductor, _tensionLineaV);
                var resultado = caidaCalc.Calcular(transformadores, limiteAdmisiblePorcentual: _limiteCaidaPorcentual);

                double corrienteMax = resultado.Tramos.Count > 0 ? resultado.Tramos.Max(t => t.CorrienteA) : 0;

                var ampCalc = new AmpacidadPerdidasCalculator(conductor, _tensionLineaV);
                bool cumpleAmp = ampCalc.VerificarAmpacidad(corrienteMax, out _);
                var perdidas = ampCalc.PerdidasTotales(resultado, costoKwh: costoKwh, factorPerdidas: factorPerdidas);

                evaluaciones.Add(new EvaluacionConductor
                {
                    Conductor = conductor,
                    CorrienteMaximaA = corrienteMax,
                    CaidaTensionPorcentual = resultado.CaidaTensionPorcentual,
                    CumpleCaidaTension = resultado.CumpleNormativa,
                    CumpleAmpacidad = cumpleAmp,
                    PerdidaEnergiaKwhAnio = perdidas.PerdidaEnergiaKwhAnio,
                    CostoPerdidasAnual = perdidas.CostoAnual
                });
            }

            return evaluaciones.OrderBy(e => e.Conductor.SeccionMm2).ToList();
        }

        /// <summary>Conductor recomendado: el de menor sección que cumple, priorizando menor costo de pérdidas.</summary>
        public EvaluacionConductor? Recomendar(IEnumerable<Conductor> catalogo, List<Transformador> transformadores,
            double costoKwh = 0.1, double factorPerdidas = 0.3)
        {
            var aptos = Evaluar(catalogo, transformadores, costoKwh, factorPerdidas).Where(e => e.Apto).ToList();
            if (aptos.Count == 0) return null;
            // El de menor sección apto; a igualdad, menor costo de pérdidas
            return aptos.OrderBy(e => e.Conductor.SeccionMm2).ThenBy(e => e.CostoPerdidasAnual).First();
        }
    }
}
