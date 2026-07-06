namespace LineCalc.Core.Calculators
{
    public enum TipoSuelo { TierraVegetal, Arcilloso, Humedo, Arenoso, Pedregoso, Rocoso }

    public class PuestaTierraResultado
    {
        public double ResistenciaOhm { get; set; }
        public int CantidadJabalinas { get; set; }
        public bool CumpleLimite { get; set; }
    }

    /// <summary>
    /// Cálculo simplificado de puesta a tierra con jabalinas (electrodo vertical), fórmula de Dwight.
    /// </summary>
    public class PuestaTierraCalculator
    {
        // Resistividad del terreno (Ω·m) - valores medios de referencia (IEEE 80 / REBT).
        // La resistividad real varía mucho con la humedad y temperatura: medir en obra.
        private static readonly Dictionary<TipoSuelo, double> _resistividad = new()
        {
            { TipoSuelo.Humedo,        50 },
            { TipoSuelo.TierraVegetal, 100 },
            { TipoSuelo.Arcilloso,     150 },
            { TipoSuelo.Arenoso,       400 },
            { TipoSuelo.Pedregoso,     800 },
            { TipoSuelo.Rocoso,        3000 },
        };

        /// <summary>Resistencia de una jabalina vertical (Ω). L y diámetro en metros.</summary>
        public double ResistenciaJabalina(TipoSuelo suelo, double longitudM = 1.5, double diametroM = 0.014)
        {
            double rho = _resistividad[suelo];
            return (rho / (2 * Math.PI * longitudM)) * (Math.Log(8 * longitudM / diametroM) - 1);
        }

        /// <summary>Resistencia equivalente de N jabalinas en paralelo (factor de apantallamiento simplificado 0.8 para N&gt;1).</summary>
        public PuestaTierraResultado Calcular(TipoSuelo suelo, double resistenciaMaximaOhm, double longitudJabalinaM = 1.5)
        {
            double rUna = ResistenciaJabalina(suelo, longitudJabalinaM);
            int n = 1;
            double rTotal = rUna;
            double factorApantallamiento = 0.8;

            while (rTotal > resistenciaMaximaOhm && n < 20)
            {
                n++;
                rTotal = (rUna / n) / factorApantallamiento;
            }

            return new PuestaTierraResultado
            {
                ResistenciaOhm = rTotal,
                CantidadJabalinas = n,
                CumpleLimite = rTotal <= resistenciaMaximaOhm
            };
        }
    }
}
