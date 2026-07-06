namespace LineCalc.Core.Models
{
    public enum TipoUsuario { Domiciliario, IndustrialPequeno }

    /// <summary>Tipo constructivo de la subestación transformadora MT/BT.</summary>
    public enum TipoSubestacion { Aerea, ANivel, Interior }

    public class UsuarioElectrico
    {
        public string Nombre { get; set; } = string.Empty;
        public TipoUsuario Tipo { get; set; }
        public double PotenciaConectadaKw { get; set; }
        public double FactorDemanda { get; set; } = 0.55; // default residencial
    }

    public class Transformador
    {
        public string Id { get; set; } = string.Empty;
        public double DistanciaKm { get; set; }           // ubicación sobre la línea
        public double CosPhi { get; set; } = 0.9;

        /// <summary>Zona Eléctrica de Transformación a la que pertenece el trafo.</summary>
        public string Zet { get; set; } = string.Empty;
        /// <summary>Tipo constructivo de la subestación (afecta el cómputo de materiales).</summary>
        public TipoSubestacion TipoSubestacion { get; set; } = TipoSubestacion.Aerea;

        public List<UsuarioElectrico> Usuarios { get; set; } = new();

        // Potencia diversificada requerida (kVA)
        public double PotenciaCalculadaKva()
        {
            double sumaKw = Usuarios.Sum(u => u.PotenciaConectadaKw * u.FactorDemanda);
            return sumaKw / CosPhi;
        }

        // Normaliza a valores comerciales estándar
        public double PotenciaNormalizadaKva()
        {
            double[] normalizados = { 5, 10, 15, 25, 37.5, 50, 75, 100, 160, 250, 315, 500 };
            double requerida = PotenciaCalculadaKva();
            foreach (var n in normalizados)
                if (n >= requerida) return n;
            return normalizados[^1];
        }

        public double CorrienteNominalA(double tensionLineaV)
            => (PotenciaNormalizadaKva() * 1000) / (Math.Sqrt(3) * tensionLineaV);
    }
}
