using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    public class CortocircuitoResultado
    {
        public double DistanciaKm { get; set; }
        public double CorrienteTrifasicaKa { get; set; }   // falla trifásica (kA)
        public double CorrienteMonofasicaKa { get; set; }  // falla fase-tierra (kA)
        public double ImpedanciaTotalOhm { get; set; }
    }

    /// <summary>
    /// Cálculo de corrientes de cortocircuito por el método de las impedancias.
    /// Considera la potencia de cortocircuito de la red aguas arriba más la impedancia de la línea
    /// hasta el punto de falla. Valores orientativos para dimensionar poder de corte de protecciones.
    /// </summary>
    public class CortocircuitoCalculator
    {
        private readonly Conductor _conductor;
        private readonly double _tensionLineaV;
        private readonly double _potenciaCcRedMva;

        /// <param name="potenciaCcRedMva">Potencia de cortocircuito de la red en el punto de alimentación (MVA).</param>
        public CortocircuitoCalculator(Conductor conductor, double tensionLineaV, double potenciaCcRedMva = 100)
        {
            _conductor = conductor;
            _tensionLineaV = tensionLineaV;
            _potenciaCcRedMva = potenciaCcRedMva;
        }

        /// <summary>Impedancia equivalente de la red aguas arriba (Ω), referida a la tensión de línea.</summary>
        public double ImpedanciaRedOhm()
            => (_tensionLineaV * _tensionLineaV) / (_potenciaCcRedMva * 1_000_000);

        /// <summary>Corriente de cortocircuito trifásica y monofásica en un punto a la distancia indicada.</summary>
        public CortocircuitoResultado Calcular(double distanciaKm)
        {
            double zRed = ImpedanciaRedOhm();

            // Impedancia de la línea hasta el punto de falla (secuencia directa)
            double rLinea = _conductor.ResistenciaOhmKm * distanciaKm;
            double xLinea = _conductor.ReactanciaOhmKm * distanciaKm;

            // Módulo de la impedancia total (red modelada como reactancia pura)
            double rTotal = rLinea;
            double xTotal = zRed + xLinea;
            double zTotal = Math.Sqrt(rTotal * rTotal + xTotal * xTotal);

            double icc3f = _tensionLineaV / (Math.Sqrt(3) * zTotal);

            // Falla monofásica aproximada (secuencia homopolar ~3x la directa como estimación conservadora)
            double zHomopolar = 3 * zTotal;
            double icc1f = (Math.Sqrt(3) * _tensionLineaV) / (2 * zTotal + zHomopolar);

            return new CortocircuitoResultado
            {
                DistanciaKm = distanciaKm,
                ImpedanciaTotalOhm = zTotal,
                CorrienteTrifasicaKa = icc3f / 1000.0,
                CorrienteMonofasicaKa = icc1f / 1000.0
            };
        }

        /// <summary>Perfil de cortocircuito en el origen y en cada transformador de la línea.</summary>
        public List<CortocircuitoResultado> Perfil(IEnumerable<Transformador> transformadores)
        {
            var puntos = new List<double> { 0 };
            puntos.AddRange(transformadores.Select(t => t.DistanciaKm));
            return puntos.Distinct().OrderBy(d => d).Select(Calcular).ToList();
        }
    }
}
