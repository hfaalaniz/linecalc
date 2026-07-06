using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    public class ProteccionResultado
    {
        public string TransformadorId { get; set; } = string.Empty;
        public double CorrienteNominalA { get; set; }
        public double CorrienteInrushA { get; set; }        // corriente de energización (~inrush)
        public double FusibleSeleccionadoA { get; set; }    // calibre normalizado (tipo K)
        public bool CubreInrush { get; set; }               // el fusible no debe operar ante el inrush
        public double CorrienteCcMinimaKa { get; set; }     // Icc mínima en el punto (para verificar sensibilidad)
        public bool CumpleSensibilidad { get; set; }        // el fusible debe fundir ante la falla mínima
        public string Observacion { get; set; } = string.Empty;
    }

    /// <summary>
    /// Selección y verificación de fusibles de expulsión (tipo K) para protección de transformadores MT.
    /// Criterios: el fusible soporta la corriente nominal y el inrush, y funde ante la corriente de falla.
    /// </summary>
    public class ProteccionCalculator
    {
        // Calibres normalizados de fusibles tipo K (A)
        private static readonly double[] _calibresK = { 1, 2, 3, 5, 6, 8, 10, 12, 15, 20, 25, 30, 40, 50, 65, 80, 100, 140, 200 };

        private readonly double _tensionLineaV;
        private readonly double _factorInrush;

        /// <param name="factorInrush">Múltiplo de la corriente nominal para la energización (típico 8-12x en trafos MT).</param>
        public ProteccionCalculator(double tensionLineaV, double factorInrush = 10)
        {
            _tensionLineaV = tensionLineaV;
            _factorInrush = factorInrush;
        }

        public ProteccionResultado Seleccionar(Transformador trafo, double corrienteCcMinimaKa = 0)
        {
            double iNom = trafo.CorrienteNominalA(_tensionLineaV);
            double iInrush = iNom * _factorInrush;

            // El fusible debe soportar 1.5x la nominal de forma continua (margen de sobrecarga)
            double iMinimaFusible = iNom * 1.5;
            double fusible = _calibresK.FirstOrDefault(c => c >= iMinimaFusible);
            if (fusible == 0) fusible = _calibresK[^1];

            // El inrush (t≈0.1s) no debe fundir el fusible: como regla práctica, I_inrush < ~12x calibre
            bool cubreInrush = iInrush < fusible * 12;

            // Sensibilidad: la corriente de falla mínima debe superar ampliamente el calibre (>2x)
            double iccMinA = corrienteCcMinimaKa * 1000;
            bool cumpleSensibilidad = corrienteCcMinimaKa <= 0 || iccMinA > fusible * 2;

            return new ProteccionResultado
            {
                TransformadorId = trafo.Id,
                CorrienteNominalA = iNom,
                CorrienteInrushA = iInrush,
                FusibleSeleccionadoA = fusible,
                CubreInrush = cubreInrush,
                CorrienteCcMinimaKa = corrienteCcMinimaKa,
                CumpleSensibilidad = cumpleSensibilidad,
                Observacion = (cubreInrush ? "" : "Revisar: posible operación ante inrush. ") +
                              (cumpleSensibilidad ? "" : "Revisar: baja sensibilidad ante falla mínima.")
            };
        }

        /// <summary>
        /// Verifica la coordinación entre un fusible aguas abajo (protector) y otro aguas arriba (protegido).
        /// Regla simplificada: el protegido debe ser al menos 2 calibres mayor.
        /// </summary>
        public bool CoordinaConAguasArriba(double fusibleProtectorA, double fusibleAguasArribaA)
            => fusibleAguasArribaA >= fusibleProtectorA * 2;
    }
}
