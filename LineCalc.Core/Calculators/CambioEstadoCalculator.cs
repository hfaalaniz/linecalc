using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    /// <summary>Hipótesis de estado del conductor (temperatura + sobrecarga por viento/hielo).</summary>
    public class EstadoConductor
    {
        public string Nombre { get; set; } = string.Empty;
        public double TemperaturaC { get; set; }
        public double SobrecargaKgM { get; set; } = 0; // sobrecarga adicional (viento/hielo) en kg/m
    }

    public class CambioEstadoResultado
    {
        public EstadoConductor Estado { get; set; } = null!;
        public double TensionHorizontalKg { get; set; }
        public double TensionKgMm2 { get; set; }
        public double FlechaM { get; set; }
        public bool CumpleTensionAdmisible { get; set; }
    }

    /// <summary>
    /// Ecuación de cambio de estado (o de la variación de estado) para el cálculo mecánico de conductores.
    /// A partir de un estado inicial conocido (tensión de tendido a cierta temperatura y carga), determina
    /// la tensión y flecha del conductor en cualquier otro estado (temperatura/sobrecarga distintas).
    /// </summary>
    public class CambioEstadoCalculator
    {
        private readonly Conductor _conductor;
        private readonly double _vanoReglaM;

        public CambioEstadoCalculator(Conductor conductor, double vanoReglaM)
        {
            _conductor = conductor;
            _vanoReglaM = vanoReglaM;
        }

        /// <summary>
        /// Resuelve la ecuación de cambio de estado. La incógnita es la tensión horizontal σ2 (kg/mm²)
        /// en el estado final, dada la tensión σ1 del estado inicial.
        /// σ2² · [σ2 - K] = M   (forma cúbica reducida), resuelta numéricamente (Newton-Raphson).
        /// </summary>
        public CambioEstadoResultado Resolver(EstadoConductor estadoInicial, double tensionInicialKgMm2, EstadoConductor estadoFinal)
        {
            double a = _vanoReglaM;
            double s = _conductor.SeccionMm2;
            double e = _conductor.ModuloElasticidadKgMm2;
            double alpha = _conductor.CoefDilatacion;

            // Peso por unidad de longitud en cada estado (kg/m), incluyendo sobrecargas
            double p1 = (_conductor.PesoKgPorKm / 1000.0) + estadoInicial.SobrecargaKgM;
            double p2 = (_conductor.PesoKgPorKm / 1000.0) + estadoFinal.SobrecargaKgM;

            // Cargas específicas (kg/(mm²·m)) = peso / sección
            double m1 = p1 / s;
            double m2 = p2 / s;

            double sigma1 = tensionInicialKgMm2;

            // Término constante K de la ecuación:
            // σ2 + (E·a²·m2²)/(24·σ2²) = σ1 - E·α·(θ2-θ1) - (E·a²·m1²)/(24·σ1²) + (E·a²·m2²)/(24·σ2²)... reordenado a:
            // σ2³ + σ2²·(K) = (E·a²·m2²)/24
            double dTemp = estadoFinal.TemperaturaC - estadoInicial.TemperaturaC;
            double A = (e * a * a) / 24.0;
            double K = e * alpha * dTemp + A * (m1 * m1) / (sigma1 * sigma1) - sigma1;

            // Resolver: σ2³ + K·σ2² - A·m2² = 0
            double C = A * m2 * m2;
            double sigma2 = ResolverCubica(K, C, sigma1);

            double tensionHorizontal = sigma2 * s; // kg
            double flecha = (p2 * a * a) / (8 * tensionHorizontal);

            return new CambioEstadoResultado
            {
                Estado = estadoFinal,
                TensionKgMm2 = sigma2,
                TensionHorizontalKg = tensionHorizontal,
                FlechaM = flecha,
                CumpleTensionAdmisible = tensionHorizontal <= _conductor.CargaRoturaAdmisibleKg()
            };
        }

        /// <summary>Resuelve σ³ + K·σ² − C = 0 (σ &gt; 0) por Newton-Raphson.</summary>
        private static double ResolverCubica(double k, double c, double semilla)
        {
            double sigma = semilla > 0 ? semilla : 1;
            for (int i = 0; i < 100; i++)
            {
                double f = sigma * sigma * sigma + k * sigma * sigma - c;
                double df = 3 * sigma * sigma + 2 * k * sigma;
                if (Math.Abs(df) < 1e-9) break;
                double next = sigma - f / df;
                if (next <= 0) next = sigma / 2;
                if (Math.Abs(next - sigma) < 1e-6) { sigma = next; break; }
                sigma = next;
            }
            return sigma;
        }

        /// <summary>
        /// Tabla de tendido: resuelve el estado en varias hipótesis a partir del estado inicial de referencia.
        /// </summary>
        public List<CambioEstadoResultado> Tabla(EstadoConductor estadoInicial, double tensionInicialKgMm2, IEnumerable<EstadoConductor> estados)
            => estados.Select(e => Resolver(estadoInicial, tensionInicialKgMm2, e)).ToList();

        /// <summary>Estados climáticos habituales para líneas MT/BT (mínima, media, máxima, y máxima con viento).</summary>
        public static List<EstadoConductor> EstadosTipicos(double sobrecargaVientoKgM = 0) => new()
        {
            new EstadoConductor { Nombre = "Temperatura mínima (-5°C)", TemperaturaC = -5 },
            new EstadoConductor { Nombre = "Temperatura media (16°C)", TemperaturaC = 16 },
            new EstadoConductor { Nombre = "Temperatura máxima (50°C)", TemperaturaC = 50 },
            new EstadoConductor { Nombre = "Viento máximo (16°C)", TemperaturaC = 16, SobrecargaKgM = sobrecargaVientoKgM },
        };
    }
}
