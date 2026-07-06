namespace LineCalc.Core.Models
{
    /// <summary>Tipo de estructura/soporte según su función en la traza.</summary>
    public enum TipoNodo
    {
        Alimentacion,   // origen de la línea (subestación / cabecera)
        Suspension,     // poste en alineación recta
        Angulo,         // poste de ángulo (quiebre de la traza)
        Retencion,      // poste de retención (extremos, grandes ángulos)
        Derivacion,     // poste donde nace un ramal
        Terminal        // fin de línea o de ramal
    }

    /// <summary>Geometría del tramo entre dos nodos.</summary>
    public enum TipoTramo
    {
        Recta,      // segmento recto: longitud = distancia entre nodos
        Curva90,    // quiebre a 90° (dos rectas ortogonales; longitud = suma de catetos)
        Bezier      // curva Bézier cúbica con dos puntos de control (longitud sobre la curva)
    }

    /// <summary>Clasificación eléctrica del tramo de línea.</summary>
    public enum TipoLinea { MediaTension, BajaTension, Acometida }

    /// <summary>Disposición de conductores del tramo (determina el n° de conductores).</summary>
    public enum DisposicionConductores
    {
        Trifasica,          // 3 conductores
        TrifasicaNeutro,    // 3 + neutro = 4
        Monofasica,         // 1 fase + neutro = 2
        MonofasicaMRT       // monofásico con retorno por tierra = 1
    }

    /// <summary>Estilo de trazo del tramo en el canvas.</summary>
    public enum EstiloTrazo { Continuo, Punteado, Guiones }

    /// <summary>Un nodo de la red: poste, vértice o punto de derivación, con coordenadas en metros.</summary>
    public class Nodo
    {
        public string Id { get; set; } = string.Empty;
        public double X { get; set; }   // metros (sistema del proyecto)
        public double Y { get; set; }
        public TipoNodo Tipo { get; set; } = TipoNodo.Suspension;

        /// <summary>Id del transformador ubicado en este nodo (si hay). Vincula geometría con la carga.</summary>
        public string? TransformadorId { get; set; }

        public double AlturaPosteM { get; set; } = 12;  // altura del poste (para cómputo/estructura)

        /// <summary>Desplazamiento de la etiqueta del poste respecto de su posición (m). Para reubicarla en el canvas.</summary>
        public double EtiquetaDX { get; set; } = 0;
        public double EtiquetaDY { get; set; } = 0;
    }

    /// <summary>Un tramo de línea entre dos nodos, con su geometría y datos eléctricos.</summary>
    public class Tramo
    {
        public string DesdeNodoId { get; set; } = string.Empty;
        public string HastaNodoId { get; set; } = string.Empty;
        public TipoTramo Tipo { get; set; } = TipoTramo.Recta;

        // --- Puntos de control de la curva Bézier (offsets en metros respecto de la cuerda) ---
        // Se guardan como fracción a lo largo de la cuerda (t1,t2) y desplazamiento perpendicular
        // (n1,n2), de modo que la curva se mantiene coherente al mover los postes.
        public double Ctrl1TangenteFrac { get; set; } = 1.0 / 3;  // posición del control 1 sobre la cuerda (0..1)
        public double Ctrl1NormalM { get; set; } = 0;             // desplazamiento perpendicular (m)
        public double Ctrl2TangenteFrac { get; set; } = 2.0 / 3;
        public double Ctrl2NormalM { get; set; } = 0;

        // --- Datos eléctricos / representación de la línea ---
        public TipoLinea TipoLinea { get; set; } = TipoLinea.MediaTension;
        public DisposicionConductores Disposicion { get; set; } = DisposicionConductores.Trifasica;
        public EstiloTrazo Estilo { get; set; } = EstiloTrazo.Continuo;
        /// <summary>Color de trazo en formato ARGB hex (#RRGGBB). Vacío = color por tipo de línea.</summary>
        public string ColorHex { get; set; } = string.Empty;

        /// <summary>Desplazamiento de la etiqueta de longitud respecto del punto medio del tramo (m).</summary>
        public double EtiquetaDX { get; set; } = 0;
        public double EtiquetaDY { get; set; } = 0;

        /// <summary>Número de conductores del tramo según la disposición.</summary>
        public int NumeroConductores => Disposicion switch
        {
            DisposicionConductores.Trifasica => 3,
            DisposicionConductores.TrifasicaNeutro => 4,
            DisposicionConductores.Monofasica => 2,
            DisposicionConductores.MonofasicaMRT => 1,
            _ => 3
        };
    }

    /// <summary>
    /// Red geométrica de la línea (grafo/árbol). El nodo de Alimentación es la raíz; cada tramo
    /// conecta dos nodos. Soporta ramales (topología de árbol) para derivaciones.
    /// Es la fuente de verdad de la que se derivan longitudes y distancias para el cálculo.
    /// </summary>
    public class RedGeometrica
    {
        public double EscalaMetrosPorUnidad { get; set; } = 1.0; // metros que representa 1 unidad de canvas
        public List<Nodo> Nodos { get; set; } = new();
        public List<Tramo> Tramos { get; set; } = new();

        public Nodo? BuscarNodo(string id) => Nodos.FirstOrDefault(n => n.Id == id);

        /// <summary>Nodo de alimentación (raíz). Si no hay uno marcado, toma el primero.</summary>
        public Nodo? Raiz() => Nodos.FirstOrDefault(n => n.Tipo == TipoNodo.Alimentacion) ?? Nodos.FirstOrDefault();

        /// <summary>Distancia euclídea entre dos nodos, en metros.</summary>
        public double DistanciaEntre(Nodo a, Nodo b)
            => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>Longitud real del conductor en un tramo (m), según su geometría.</summary>
        public double LongitudTramoM(Tramo tramo)
        {
            var a = BuscarNodo(tramo.DesdeNodoId);
            var b = BuscarNodo(tramo.HastaNodoId);
            if (a == null || b == null) return 0;

            double cuerda = DistanciaEntre(a, b);
            return tramo.Tipo switch
            {
                // Quiebre a 90°: la traza va por dos catetos ortogonales, con el vértice en (b.X, a.Y).
                // Longitud = suma de catetos = |ΔX| + |ΔY|.
                TipoTramo.Curva90 => Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y),
                // Bézier: longitud por integración numérica sobre la curva real.
                TipoTramo.Bezier => LongitudBezier(tramo, a, b),
                _ => cuerda
            };
        }

        /// <summary>
        /// Puntos de control de la Bézier cúbica en coordenadas de mundo (P0, P1, P2, P3).
        /// P0/P3 son los postes; P1/P2 se derivan de la posición sobre la cuerda + offset perpendicular.
        /// </summary>
        public (double x, double y)[] PuntosControlBezier(Tramo tramo)
        {
            var a = BuscarNodo(tramo.DesdeNodoId);
            var b = BuscarNodo(tramo.HastaNodoId);
            if (a == null || b == null) return Array.Empty<(double, double)>();

            double dx = b.X - a.X, dy = b.Y - a.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            // Normal unitaria a la cuerda
            double nx = 0, ny = 0;
            if (len > 1e-9) { nx = -dy / len; ny = dx / len; }

            (double, double) Ctrl(double frac, double normalM)
                => (a.X + dx * frac + nx * normalM, a.Y + dy * frac + ny * normalM);

            var p1 = Ctrl(tramo.Ctrl1TangenteFrac, tramo.Ctrl1NormalM);
            var p2 = Ctrl(tramo.Ctrl2TangenteFrac, tramo.Ctrl2NormalM);
            return new[] { (a.X, a.Y), p1, p2, (b.X, b.Y) };
        }

        /// <summary>Longitud de la Bézier cúbica por integración adaptativa (muestreo de 32 segmentos).</summary>
        private double LongitudBezier(Tramo tramo, Nodo a, Nodo b)
        {
            var p = PuntosControlBezier(tramo);
            if (p.Length < 4) return DistanciaEntre(a, b);

            const int n = 32;
            double largo = 0;
            (double x, double y) anterior = p[0];
            for (int i = 1; i <= n; i++)
            {
                double t = (double)i / n;
                var punto = PuntoBezier(p, t);
                largo += Math.Sqrt(Math.Pow(punto.x - anterior.x, 2) + Math.Pow(punto.y - anterior.y, 2));
                anterior = punto;
            }
            return largo;
        }

        /// <summary>Punto de la Bézier cúbica en el parámetro t (0..1).</summary>
        public static (double x, double y) PuntoBezier((double x, double y)[] p, double t)
        {
            double u = 1 - t;
            double b0 = u * u * u, b1 = 3 * u * u * t, b2 = 3 * u * t * t, b3 = t * t * t;
            return (b0 * p[0].x + b1 * p[1].x + b2 * p[2].x + b3 * p[3].x,
                    b0 * p[0].y + b1 * p[1].y + b2 * p[2].y + b3 * p[3].y);
        }

        public double LongitudTotalM() => Tramos.Sum(LongitudTramoM);

        /// <summary>Tramos que salen de un nodo (hacia adelante en el árbol).</summary>
        public IEnumerable<Tramo> TramosDesde(string nodoId)
            => Tramos.Where(t => t.DesdeNodoId == nodoId);
    }
}
