namespace LineCalc.Core.Models
{
    public enum RubroMaterial
    {
        Conductores,
        Postes,
        Crucetas,
        Aisladores,
        Morseteria,
        Protecciones,
        PuestaTierra,
        Transformadores,
        Accesorios,
        ManoDeObra
    }

    public enum TipoComponenteApu { Material, ManoDeObra, Equipo, Transporte }

    /// <summary>Un insumo dentro del análisis de precio unitario (APU) de un material.</summary>
    public class ComponenteApu
    {
        public string Descripcion { get; set; } = string.Empty;
        public TipoComponenteApu Tipo { get; set; } = TipoComponenteApu.Material;
        public string Unidad { get; set; } = "u";
        public double Cantidad { get; set; }         // cantidad de insumo por unidad del ítem
        public double PrecioUnitario { get; set; }
        public double Rendimiento { get; set; } = 1; // factor de rendimiento/desperdicio (>=1 encarece)

        public double Costo => Cantidad * PrecioUnitario * Rendimiento;
    }

    /// <summary>
    /// Un material o insumo del catálogo. El precio unitario puede cargarse directo o derivarse
    /// de un análisis de precio unitario (APU): la lista de componentes que lo integran.
    /// </summary>
    public class Material
    {
        public string Codigo { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public RubroMaterial Rubro { get; set; }
        public string Unidad { get; set; } = "u";       // u, m, km, kg, gl, hs...
        public double PrecioUnitario { get; set; }

        /// <summary>Componentes del APU. Si está vacío, se usa <see cref="PrecioUnitario"/> directo.</summary>
        public List<ComponenteApu> Apu { get; set; } = new();

        public bool TieneApu => Apu.Count > 0;

        /// <summary>Precio unitario efectivo: suma del APU si existe, o el precio directo.</summary>
        public double PrecioEfectivo => TieneApu ? Apu.Sum(c => c.Costo) : PrecioUnitario;

        /// <summary>Recalcula y fija PrecioUnitario a partir del APU (si lo hay).</summary>
        public void ActualizarPrecioDesdeApu()
        {
            if (TieneApu) PrecioUnitario = Math.Round(PrecioEfectivo, 4);
        }

        public Material Clonar()
        {
            var copia = (Material)MemberwiseClone();
            copia.Apu = Apu.Select(c => new ComponenteApu
            {
                Descripcion = c.Descripcion, Tipo = c.Tipo, Unidad = c.Unidad,
                Cantidad = c.Cantidad, PrecioUnitario = c.PrecioUnitario, Rendimiento = c.Rendimiento
            }).ToList();
            return copia;
        }
    }

    /// <summary>Un renglón del cómputo métrico: material + cantidad. El subtotal se deriva del precio.</summary>
    public class ItemComputo
    {
        public string Codigo { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public RubroMaterial Rubro { get; set; }
        public string Unidad { get; set; } = "u";
        public double Cantidad { get; set; }
        public double PrecioUnitario { get; set; }
        public string Origen { get; set; } = string.Empty;  // "auto" | "manual" (trazabilidad del cómputo)

        /// <summary>Copia del APU del material (para mostrar el desglose en la memoria), si lo tiene.</summary>
        public List<ComponenteApu> Apu { get; set; } = new();

        public double Subtotal => Cantidad * PrecioUnitario;

        public static ItemComputo Desde(Material m, double cantidad, string origen = "manual") => new()
        {
            Codigo = m.Codigo,
            Descripcion = m.Descripcion,
            Rubro = m.Rubro,
            Unidad = m.Unidad,
            Cantidad = cantidad,
            PrecioUnitario = m.PrecioEfectivo,
            Origen = origen,
            Apu = m.Clonar().Apu
        };
    }

    /// <summary>
    /// Presupuesto del proyecto: lista de ítems computados más los parámetros comerciales
    /// (moneda, gastos generales, beneficio e IVA) para llegar al total final.
    /// </summary>
    public class Presupuesto
    {
        public string Moneda { get; set; } = "$";
        public DateTime FechaLista { get; set; } = DateTime.Today;
        public double GastosGeneralesPorc { get; set; } = 15;  // % sobre costo directo
        public double BeneficioPorc { get; set; } = 10;        // % sobre (directo + GG)
        public double IvaPorc { get; set; } = 21;              // % sobre subtotal
        public List<ItemComputo> Items { get; set; } = new();

        // --- Cálculos del presupuesto ---
        public double CostoDirecto => Items.Sum(i => i.Subtotal);
        public double CostoMateriales => Items.Where(i => i.Rubro != RubroMaterial.ManoDeObra).Sum(i => i.Subtotal);
        public double CostoManoObra => Items.Where(i => i.Rubro == RubroMaterial.ManoDeObra).Sum(i => i.Subtotal);
        public double GastosGenerales => CostoDirecto * GastosGeneralesPorc / 100.0;
        public double Beneficio => (CostoDirecto + GastosGenerales) * BeneficioPorc / 100.0;
        public double SubtotalNeto => CostoDirecto + GastosGenerales + Beneficio;
        public double Iva => SubtotalNeto * IvaPorc / 100.0;
        public double Total => SubtotalNeto + Iva;

        /// <summary>Subtotales por rubro (para el resumen del presupuesto).</summary>
        public IEnumerable<(RubroMaterial Rubro, double Subtotal)> PorRubro()
            => Items.GroupBy(i => i.Rubro)
                    .Select(g => (g.Key, g.Sum(i => i.Subtotal)))
                    .OrderBy(x => x.Key);
    }
}
