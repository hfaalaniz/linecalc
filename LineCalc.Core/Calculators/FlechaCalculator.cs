using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    /// <summary>
    /// Cálculo de flecha (sag) y tensión mecánica por método de la parábola
    /// (aproximación válida para vanos &lt; ~300-400m, error despreciable en líneas rurales de MT/BT).
    /// </summary>
    public class FlechaCalculator
    {
        private readonly Conductor _conductor;

        public FlechaCalculator(Conductor conductor)
        {
            _conductor = conductor;
        }

        /// <summary>
        /// Flecha máxima en el vano (m), considerando peso propio del conductor
        /// más sobrecarga de viento/hielo si se indica (kg/m adicional).
        /// </summary>
        public ResultadoVano Calcular(Vano vano, double sobrecargaKgM = 0, double distanciaMinimaSeguridadM = 5.5)
        {
            double pesoTotalKgM = (_conductor.PesoKgPorKm / 1000.0) + sobrecargaKgM;
            double tensionHorizontalKg = _conductor.SeccionMm2 * vano.TensionMecanicaKgMm2;

            // Flecha (vano nivelado): f = (p * a^2) / (8 * T)
            double a = vano.LongitudM;
            double flecha = (pesoTotalKgM * a * a) / (8 * tensionHorizontalKg);

            // Corrección por desnivel (aprox.): flecha efectiva en el punto más bajo
            if (vano.DesnivelM != 0)
            {
                double factorDesnivel = Math.Sqrt(1 + Math.Pow(vano.DesnivelM / a, 2));
                flecha *= factorDesnivel;
            }

            // Longitud real del cable en el vano (aprox. parábola)
            double longitudCable = a + (8 * flecha * flecha) / (3 * a);

            return new ResultadoVano
            {
                Vano = vano,
                FlechaM = flecha,
                TensionHorizontalKg = tensionHorizontalKg,
                LongitudCableM = longitudCable,
                CumpleDistanciaMinima = flecha <= distanciaMinimaSeguridadM
            };
        }

        /// <summary>
        /// Vano regla (vano ideal a igual tensión mecánica en terreno ondulado).
        /// </summary>
        public double VanoRegla(IEnumerable<double> longitudesVanos)
        {
            var vanos = longitudesVanos.ToArray();
            double sumaCubos = vanos.Sum(v => Math.Pow(v, 3));
            double sumaLongitudes = vanos.Sum();
            return Math.Sqrt(sumaCubos / sumaLongitudes);
        }

        /// <summary>
        /// Verifica si la carga de tendido está dentro del margen de seguridad admisible.
        /// </summary>
        public bool VerificarTensionAdmisible(double tensionHorizontalKg, double factorSeguridad = 3.0)
            => tensionHorizontalKg <= _conductor.CargaRoturaAdmisibleKg(factorSeguridad);
    }
}
