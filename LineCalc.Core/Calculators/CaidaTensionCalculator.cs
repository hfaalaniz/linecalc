using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    public class TramoResultado
    {
        public double DesdeKm { get; set; }
        public double HastaKm { get; set; }
        public double CorrienteA { get; set; }
        public double CaidaTensionV { get; set; }
    }

    public class ResultadoLinea
    {
        public List<TramoResultado> Tramos { get; set; } = new();
        public double CaidaTensionTotalV { get; set; }
        public double CaidaTensionPorcentual { get; set; }
        public bool CumpleNormativa { get; set; } // < 5% típico AEA
    }

    public class CaidaTensionCalculator
    {
        private readonly Conductor _conductor;
        private readonly double _tensionLineaV;
        private readonly double _senPhi;

        public CaidaTensionCalculator(Conductor conductor, double tensionLineaV, double cosPhi = 0.9)
        {
            _conductor = conductor;
            _tensionLineaV = tensionLineaV;
            _senPhi = Math.Sqrt(1 - cosPhi * cosPhi);
        }

        /// <summary>
        /// Calcula caída de tensión acumulada considerando transformadores distribuidos a lo largo de la línea.
        /// El primer tramo va desde el origen (0km) hasta el transformador más cercano, y así sucesivamente.
        /// </summary>
        public ResultadoLinea Calcular(List<Transformador> transformadores, double cosPhi = 0.9, double limiteAdmisiblePorcentual = 5.0)
        {
            var ordenados = transformadores.OrderBy(t => t.DistanciaKm).ToList();
            var resultado = new ResultadoLinea();
            double distanciaAnterior = 0;

            for (int i = 0; i < ordenados.Count; i++)
            {
                // Corriente del tramo = suma de potencias de todos los transformadores aguas abajo (incluido el actual)
                double potenciaAcumuladaKva = ordenados.Skip(i).Sum(t => t.PotenciaNormalizadaKva());
                double corriente = (potenciaAcumuladaKva * 1000) / (Math.Sqrt(3) * _tensionLineaV);
                double longitudTramo = ordenados[i].DistanciaKm - distanciaAnterior;

                double caidaV = Math.Sqrt(3) * corriente * longitudTramo *
                                (_conductor.ResistenciaOhmKm * cosPhi + _conductor.ReactanciaOhmKm * _senPhi);

                resultado.Tramos.Add(new TramoResultado
                {
                    DesdeKm = distanciaAnterior,
                    HastaKm = ordenados[i].DistanciaKm,
                    CorrienteA = corriente,
                    CaidaTensionV = caidaV
                });

                distanciaAnterior = ordenados[i].DistanciaKm;
            }

            resultado.CaidaTensionTotalV = resultado.Tramos.Sum(t => t.CaidaTensionV);
            resultado.CaidaTensionPorcentual = (resultado.CaidaTensionTotalV / _tensionLineaV) * 100;
            resultado.CumpleNormativa = resultado.CaidaTensionPorcentual <= limiteAdmisiblePorcentual;

            return resultado;
        }
    }
}
