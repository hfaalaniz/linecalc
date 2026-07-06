using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    // Zonas climáticas según AEA 95301 (Argentina). A: llanura, B: sierras/mesetas,
    // C: cordillera/Patagonia (viento fuerte), D: alta montaña (hielo).
    public enum ZonaAEA { A_Llanura, B_SierrasMesetas, C_Patagonia, D_AltaMontania }

    public class SobrecargaCalculator
    {
        // Presión dinámica de viento (kg/m²), espesor de manguito de hielo (mm) y coeficiente
        // de forma Cf por zona (AEA 95301, valores de referencia — verificar con el mapa eólico local).
        private static readonly Dictionary<ZonaAEA, (double presionVientoKgM2, double espesorHieloMm, double coefForma)> _zonas = new()
        {
            { ZonaAEA.A_Llanura,        (35,  0, 1.0) },
            { ZonaAEA.B_SierrasMesetas, (50,  0, 1.0) },
            { ZonaAEA.C_Patagonia,      (75,  0, 1.0) },
            { ZonaAEA.D_AltaMontania,   (50, 15, 1.0) },
        };

        /// <summary>Sobrecarga de viento (kg/m) = presión · Cf · diámetro proyectado (con hielo si corresponde).</summary>
        public double SobrecargaVientoKgM(Conductor conductor, ZonaAEA zona)
        {
            var (presion, espesorHielo, cf) = _zonas[zona];
            // El viento actúa sobre el diámetro del conductor más el manguito de hielo
            double diametroExpuestoM = (conductor.DiametroMm + 2 * espesorHielo) / 1000.0;
            return presion * cf * diametroExpuestoM; // kg/m aplicado horizontalmente
        }

        public double SobrecargaHieloKgM(Conductor conductor, ZonaAEA zona)
        {
            var (_, espesorMm, _) = _zonas[zona];
            if (espesorMm <= 0) return 0;
            double diametroM = conductor.DiametroMm / 1000.0;
            double espesorM = espesorMm / 1000.0;
            double densidadHielo = 900; // kg/m3
            double areaHieloM2 = Math.PI * espesorM * (diametroM + espesorM);
            return areaHieloM2 * densidadHielo; // kg/m (peso adicional)
        }

        /// <summary>Carga total resultante (peso propio + hielo, más componente de viento vectorial) en kg/m.</summary>
        public double CargaResultanteKgM(Conductor conductor, ZonaAEA zona)
        {
            double pesoPropio = conductor.PesoKgPorKm / 1000.0;
            double hielo = SobrecargaHieloKgM(conductor, zona);
            double viento = SobrecargaVientoKgM(conductor, zona);
            double pesoVertical = pesoPropio + hielo;
            return Math.Sqrt(pesoVertical * pesoVertical + viento * viento);
        }
    }
}
