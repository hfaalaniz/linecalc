namespace LineCalc.Core.Models
{
    public class Vano
    {
        public string IdSoporteInicio { get; set; } = string.Empty;
        public string IdSoporteFin { get; set; } = string.Empty;
        public double LongitudM { get; set; }
        public double DesnivelM { get; set; } = 0; // diferencia de altura entre soportes (terreno)
        public double TensionMecanicaKgMm2 { get; set; } // tensión de tendido (kg/mm²)
    }

    public class ResultadoVano
    {
        public Vano Vano { get; set; } = null!;
        public double FlechaM { get; set; }
        public double TensionHorizontalKg { get; set; }
        public double LongitudCableM { get; set; }
        public bool CumpleDistanciaMinima { get; set; }
    }
}
