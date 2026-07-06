using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    public class PerdidasResultado
    {
        public double CorrienteA { get; set; }
        public double PerdidaPotenciaKw { get; set; }       // pérdida por efecto Joule (kW)
        public double PerdidaEnergiaKwhAnio { get; set; }   // energía perdida anual (kWh/año)
        public double CostoAnual { get; set; }              // costo de las pérdidas ($/año)
        public double PerdidaPorcentual { get; set; }       // % respecto a la potencia transportada
    }

    /// <summary>
    /// Verificación térmica (ampacidad) y cálculo de pérdidas de energía por efecto Joule.
    /// </summary>
    public class AmpacidadPerdidasCalculator
    {
        private readonly Conductor _conductor;
        private readonly double _tensionLineaV;

        public AmpacidadPerdidasCalculator(Conductor conductor, double tensionLineaV)
        {
            _conductor = conductor;
            _tensionLineaV = tensionLineaV;
        }

        /// <summary>Verifica que la corriente de operación no supere la ampacidad de catálogo del conductor.</summary>
        public bool VerificarAmpacidad(double corrienteA, out double margenPorcentual)
        {
            double iAdm = _conductor.CorrienteAdmisibleA;
            margenPorcentual = iAdm > 0 ? (1 - corrienteA / iAdm) * 100 : 0;
            return iAdm <= 0 || corrienteA <= iAdm;
        }

        /// <summary>
        /// Pérdidas por efecto Joule en un tramo trifásico. P = 3·I²·R.
        /// </summary>
        /// <param name="corrienteA">Corriente de línea (A).</param>
        /// <param name="longitudKm">Longitud del tramo (km).</param>
        /// <param name="temperaturaOperacionC">Temperatura del conductor para corregir la resistencia.</param>
        /// <param name="factorPerdidas">Factor de pérdidas (relaciona la pérdida media con la pérdida pico, típico 0.3).</param>
        /// <param name="costoKwh">Costo de la energía ($/kWh).</param>
        public PerdidasResultado CalcularPerdidas(double corrienteA, double longitudKm,
            double temperaturaOperacionC = 50, double factorPerdidas = 0.3, double costoKwh = 0)
        {
            double rOhm = _conductor.ResistenciaAOperacion(temperaturaOperacionC) * longitudKm;
            double perdidaW = 3 * corrienteA * corrienteA * rOhm;   // pérdida instantánea (pico)
            double perdidaKw = perdidaW / 1000.0;

            // Energía anual usando el factor de pérdidas (horas equivalentes = 8760·Fp)
            double horasEquivalentes = 8760 * factorPerdidas;
            double energiaKwhAnio = perdidaKw * horasEquivalentes;

            double potenciaTransportadaKw = Math.Sqrt(3) * _tensionLineaV * corrienteA * 0.9 / 1000.0;
            double perdidaPorc = potenciaTransportadaKw > 0 ? (perdidaKw / potenciaTransportadaKw) * 100 : 0;

            return new PerdidasResultado
            {
                CorrienteA = corrienteA,
                PerdidaPotenciaKw = perdidaKw,
                PerdidaEnergiaKwhAnio = energiaKwhAnio,
                CostoAnual = energiaKwhAnio * costoKwh,
                PerdidaPorcentual = perdidaPorc
            };
        }

        /// <summary>Suma las pérdidas de todos los tramos de un resultado de caída de tensión.</summary>
        public PerdidasResultado PerdidasTotales(ResultadoLinea linea,
            double temperaturaOperacionC = 50, double factorPerdidas = 0.3, double costoKwh = 0)
        {
            double perdidaKwTotal = 0;
            double energiaTotal = 0;
            foreach (var tramo in linea.Tramos)
            {
                double longitud = tramo.HastaKm - tramo.DesdeKm;
                var p = CalcularPerdidas(tramo.CorrienteA, longitud, temperaturaOperacionC, factorPerdidas, costoKwh);
                perdidaKwTotal += p.PerdidaPotenciaKw;
                energiaTotal += p.PerdidaEnergiaKwhAnio;
            }
            return new PerdidasResultado
            {
                PerdidaPotenciaKw = perdidaKwTotal,
                PerdidaEnergiaKwhAnio = energiaTotal,
                CostoAnual = energiaTotal * costoKwh
            };
        }
    }
}
