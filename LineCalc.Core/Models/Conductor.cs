namespace LineCalc.Core.Models
{
    public enum ConductorMaterial { AAAC, ACSR, Cobre, Aluminio }

    public class Conductor
    {
        public string Nombre { get; set; } = string.Empty;
        public ConductorMaterial Material { get; set; }
        public double SeccionMm2 { get; set; }
        public double DiametroMm { get; set; }
        public double PesoKgPorKm { get; set; }          // peso propio (kg/km)
        public double CargaRoturaKg { get; set; }        // carga de rotura (kg)
        public double ResistenciaOhmKm { get; set; }      // R a 20°C (Ω/km)
        public double ReactanciaOhmKm { get; set; }       // X (Ω/km) - depende de geometría, valor típico
        public double ModuloElasticidadKgMm2 { get; set; } // E (kg/mm²)
        public double CoefDilatacion { get; set; }         // 1/°C

        // --- Datos térmicos (para ampacidad y pérdidas) ---
        public double CoefTemperaturaResistencia { get; set; } = 0.00403; // α (1/°C) - aluminio típico
        public double TemperaturaMaximaServicioC { get; set; } = 75;      // temperatura máxima admisible del conductor
        public double CorrienteAdmisibleA { get; set; }                    // ampacidad de catálogo (A) a 40°C ambiente

        public double CargaRoturaAdmisibleKg(double factorSeguridad = 3.0)
            => CargaRoturaKg / factorSeguridad;

        /// <summary>Resistencia (Ω/km) corregida a la temperatura de operación indicada.</summary>
        public double ResistenciaAOperacion(double temperaturaC)
            => ResistenciaOhmKm * (1 + CoefTemperaturaResistencia * (temperaturaC - 20));

        public Conductor Clonar() => (Conductor)MemberwiseClone();

        // ---------------------------------------------------------------
        // Catálogo de referencia. Valores basados en catálogos de fabricante y normas
        // (IEC 61089 para AAAC/ACSR aleación de aluminio, ASTM B-399, IRAM 2212).
        // R a 20°C en CC; X calculada para DMG≈1.0 m (disposición típica en MT rural).
        // Ampacidad a 40°C ambiente, 75-80°C conductor, sol y viento 0.6 m/s.
        // Ajustar siempre con la hoja de datos del fabricante y las condiciones del proyecto.
        // ---------------------------------------------------------------

        // AAAC (aleación de aluminio 6201, "Aster/Alliance") - conductores desnudos MT
        public static Conductor AAAC_35 => new Conductor
        {
            Nombre = "AAAC 35mm² (6201)",
            Material = ConductorMaterial.AAAC,
            SeccionMm2 = 34.4,
            DiametroMm = 7.5,
            PesoKgPorKm = 94,
            CargaRoturaKg = 1100,
            ResistenciaOhmKm = 0.9689,
            ReactanciaOhmKm = 0.373,
            ModuloElasticidadKgMm2 = 6000,
            CoefDilatacion = 0.000023,
            CoefTemperaturaResistencia = 0.0036,
            TemperaturaMaximaServicioC = 80,
            CorrienteAdmisibleA = 140
        };

        public static Conductor AAAC_50 => new Conductor
        {
            Nombre = "AAAC 50mm² (6201)",
            Material = ConductorMaterial.AAAC,
            SeccionMm2 = 49.5,
            DiametroMm = 9.0,
            PesoKgPorKm = 135,
            CargaRoturaKg = 1570,
            ResistenciaOhmKm = 0.6735,
            ReactanciaOhmKm = 0.363,
            ModuloElasticidadKgMm2 = 6000,
            CoefDilatacion = 0.000023,
            CoefTemperaturaResistencia = 0.0036,
            TemperaturaMaximaServicioC = 80,
            CorrienteAdmisibleA = 175
        };

        public static Conductor AAAC_70 => new Conductor
        {
            Nombre = "AAAC 70mm² (6201)",
            Material = ConductorMaterial.AAAC,
            SeccionMm2 = 70.1,
            DiametroMm = 10.7,
            PesoKgPorKm = 191,
            CargaRoturaKg = 2166,
            ResistenciaOhmKm = 0.4755,
            ReactanciaOhmKm = 0.353,
            ModuloElasticidadKgMm2 = 6000,
            CoefDilatacion = 0.000023,
            CoefTemperaturaResistencia = 0.0036,
            TemperaturaMaximaServicioC = 80,
            CorrienteAdmisibleA = 220
        };

        public static Conductor AAAC_120 => new Conductor
        {
            Nombre = "AAAC 120mm² (6201)",
            Material = ConductorMaterial.AAAC,
            SeccionMm2 = 119.4,
            DiametroMm = 14.0,
            PesoKgPorKm = 325,
            CargaRoturaKg = 3690,
            ResistenciaOhmKm = 0.2791,
            ReactanciaOhmKm = 0.337,
            ModuloElasticidadKgMm2 = 6000,
            CoefDilatacion = 0.000023,
            CoefTemperaturaResistencia = 0.0036,
            TemperaturaMaximaServicioC = 80,
            CorrienteAdmisibleA = 315
        };

        // ACSR (aluminio-acero) - designación AWG
        public static Conductor ACSR_1_0 => new Conductor
        {
            Nombre = "ACSR 1/0 AWG (Raven)",
            Material = ConductorMaterial.ACSR,
            SeccionMm2 = 53.5,
            DiametroMm = 10.11,
            PesoKgPorKm = 216,
            CargaRoturaKg = 1955,
            ResistenciaOhmKm = 0.5391,
            ReactanciaOhmKm = 0.360,
            ModuloElasticidadKgMm2 = 8100,
            CoefDilatacion = 0.0000191,
            CoefTemperaturaResistencia = 0.00403,
            TemperaturaMaximaServicioC = 75,
            CorrienteAdmisibleA = 200
        };

        public static Conductor ACSR_2_0 => new Conductor
        {
            Nombre = "ACSR 2/0 AWG (Quail)",
            Material = ConductorMaterial.ACSR,
            SeccionMm2 = 67.4,
            DiametroMm = 11.35,
            PesoKgPorKm = 273,
            CargaRoturaKg = 2452,
            ResistenciaOhmKm = 0.4275,
            ReactanciaOhmKm = 0.352,
            ModuloElasticidadKgMm2 = 8100,
            CoefDilatacion = 0.0000191,
            CoefTemperaturaResistencia = 0.00403,
            TemperaturaMaximaServicioC = 75,
            CorrienteAdmisibleA = 230
        };

        public static Conductor ACSR_4_0 => new Conductor
        {
            Nombre = "ACSR 4/0 AWG (Penguin)",
            Material = ConductorMaterial.ACSR,
            SeccionMm2 = 107.2,
            DiametroMm = 14.31,
            PesoKgPorKm = 433,
            CargaRoturaKg = 3821,
            ResistenciaOhmKm = 0.2689,
            ReactanciaOhmKm = 0.337,
            ModuloElasticidadKgMm2 = 8100,
            CoefDilatacion = 0.0000191,
            CoefTemperaturaResistencia = 0.00403,
            TemperaturaMaximaServicioC = 75,
            CorrienteAdmisibleA = 310
        };

        // Cobre desnudo - distribución BT / bajadas
        public static Conductor Cobre_25 => new Conductor
        {
            Nombre = "Cobre 25mm²",
            Material = ConductorMaterial.Cobre,
            SeccionMm2 = 25,
            DiametroMm = 6.3,
            PesoKgPorKm = 224,
            CargaRoturaKg = 970,
            ResistenciaOhmKm = 0.7268,
            ReactanciaOhmKm = 0.351,
            ModuloElasticidadKgMm2 = 12000,
            CoefDilatacion = 0.000017,
            CoefTemperaturaResistencia = 0.00393,
            TemperaturaMaximaServicioC = 70,
            CorrienteAdmisibleA = 140
        };

        /// <summary>Catálogo de fábrica (copias nuevas en cada llamada).</summary>
        public static List<Conductor> CatalogoPorDefecto() => new()
        {
            AAAC_35, AAAC_50, AAAC_70, AAAC_120, ACSR_1_0, ACSR_2_0, ACSR_4_0, Cobre_25
        };
    }
}
