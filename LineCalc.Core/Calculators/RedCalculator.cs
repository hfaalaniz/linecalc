using LineCalc.Core.Models;

namespace LineCalc.Core.Calculators
{
    /// <summary>Resultado del cálculo eléctrico de un tramo geométrico del árbol.</summary>
    public class TramoRedResultado
    {
        public string DesdeNodoId { get; set; } = string.Empty;
        public string HastaNodoId { get; set; } = string.Empty;
        public double LongitudM { get; set; }
        public double PotenciaAguasAbajoKva { get; set; }
        public double CorrienteA { get; set; }
        public double CaidaTensionV { get; set; }
        public double CaidaAcumuladaV { get; set; }   // desde la raíz hasta el nodo destino
        public double CaidaAcumuladaPorc { get; set; }
    }

    public class ResultadoRed
    {
        public List<TramoRedResultado> Tramos { get; set; } = new();
        public double LongitudTotalM { get; set; }
        public double CaidaMaximaPorc { get; set; }    // peor nodo de toda la red
        public string NodoMasDesfavorable { get; set; } = string.Empty;
        public bool CumpleNormativa { get; set; }
    }

    /// <summary>
    /// Cálculo eléctrico sobre la topología de árbol de la red geométrica. A diferencia del
    /// cálculo lineal, la corriente de cada tramo es la suma de las cargas de todo el subárbol
    /// aguas abajo (soporta ramales/derivaciones). La distancia de cada transformador se deriva
    /// de la longitud de traza acumulada desde la alimentación.
    /// </summary>
    public class RedCalculator
    {
        private readonly RedGeometrica _red;
        private readonly Conductor _conductor;
        private readonly double _tensionLineaV;
        private readonly double _cosPhi;
        private readonly double _senPhi;

        public RedCalculator(RedGeometrica red, Conductor conductor, double tensionLineaV, double cosPhi = 0.9)
        {
            _red = red;
            _conductor = conductor;
            _tensionLineaV = tensionLineaV;
            _cosPhi = cosPhi;
            _senPhi = Math.Sqrt(1 - cosPhi * cosPhi);
        }

        /// <summary>
        /// Distancia de traza (m) desde la alimentación hasta cada nodo, recorriendo el árbol.
        /// </summary>
        public Dictionary<string, double> DistanciasAcumuladas()
        {
            var dist = new Dictionary<string, double>();
            var raiz = _red.Raiz();
            if (raiz == null) return dist;

            var visitados = new HashSet<string>();
            var cola = new Queue<string>();
            dist[raiz.Id] = 0;
            cola.Enqueue(raiz.Id);
            visitados.Add(raiz.Id);

            while (cola.Count > 0)
            {
                string actual = cola.Dequeue();
                foreach (var t in TramosIncidentes(actual))
                {
                    string vecino = t.DesdeNodoId == actual ? t.HastaNodoId : t.DesdeNodoId;
                    if (visitados.Contains(vecino)) continue;
                    dist[vecino] = dist[actual] + _red.LongitudTramoM(t);
                    visitados.Add(vecino);
                    cola.Enqueue(vecino);
                }
            }
            return dist;
        }

        /// <summary>
        /// Asigna a cada transformador su DistanciaKm según la posición de su nodo en la traza.
        /// Devuelve la lista de transformadores del proyecto con las distancias actualizadas.
        /// </summary>
        public void SincronizarDistancias(List<Transformador> transformadores)
        {
            var dist = DistanciasAcumuladas();
            foreach (var nodo in _red.Nodos.Where(n => n.TransformadorId != null))
            {
                var trafo = transformadores.FirstOrDefault(t => t.Id == nodo.TransformadorId);
                if (trafo != null && dist.TryGetValue(nodo.Id, out double d))
                    trafo.DistanciaKm = d / 1000.0;
            }
        }

        /// <summary>
        /// Cálculo de caída de tensión sobre el árbol. Cada tramo lleva la corriente correspondiente
        /// a la potencia de todos los transformadores del subárbol aguas abajo.
        /// </summary>
        public ResultadoRed Calcular(List<Transformador> transformadores, double limiteAdmisiblePorc = 5.0)
        {
            var resultado = new ResultadoRed { LongitudTotalM = _red.LongitudTotalM() };
            var raiz = _red.Raiz();
            if (raiz == null) return resultado;

            // Potencia (kVA) en cada nodo = trafo ubicado ahí (si hay)
            double PotenciaNodo(string nodoId)
            {
                var n = _red.BuscarNodo(nodoId);
                if (n?.TransformadorId == null) return 0;
                var t = transformadores.FirstOrDefault(x => x.Id == n.TransformadorId);
                return t?.PotenciaNormalizadaKva() ?? 0;
            }

            var padre = new Dictionary<string, string>();
            var caidaAcum = new Dictionary<string, double> { [raiz.Id] = 0 };

            // Recorrido en profundidad para respetar orden padre->hijo
            var orden = new List<Tramo>();
            var visitados = new HashSet<string> { raiz.Id };
            var pila = new Stack<string>();
            pila.Push(raiz.Id);
            while (pila.Count > 0)
            {
                string actual = pila.Pop();
                foreach (var t in TramosIncidentes(actual))
                {
                    string hijo = t.DesdeNodoId == actual ? t.HastaNodoId : t.DesdeNodoId;
                    if (visitados.Contains(hijo)) continue;
                    padre[hijo] = actual;
                    // Guardar el tramo orientado padre->hijo (conservando la geometría de la curva)
                    orden.Add(new Tramo
                    {
                        DesdeNodoId = actual, HastaNodoId = hijo, Tipo = t.Tipo,
                        Ctrl1TangenteFrac = t.Ctrl1TangenteFrac, Ctrl1NormalM = t.Ctrl1NormalM,
                        Ctrl2TangenteFrac = t.Ctrl2TangenteFrac, Ctrl2NormalM = t.Ctrl2NormalM
                    });
                    visitados.Add(hijo);
                    pila.Push(hijo);
                }
            }

            foreach (var t in orden)
            {
                double potenciaAbajo = PotenciaSubarbol(t.HastaNodoId, PotenciaNodo);
                double longitud = _red.LongitudTramoM(t);
                double corriente = (potenciaAbajo * 1000) / (Math.Sqrt(3) * _tensionLineaV);
                double longitudKm = longitud / 1000.0;
                double caidaV = Math.Sqrt(3) * corriente * longitudKm *
                                (_conductor.ResistenciaOhmKm * _cosPhi + _conductor.ReactanciaOhmKm * _senPhi);

                double acumDestino = caidaAcum[t.DesdeNodoId] + caidaV;
                caidaAcum[t.HastaNodoId] = acumDestino;

                resultado.Tramos.Add(new TramoRedResultado
                {
                    DesdeNodoId = t.DesdeNodoId,
                    HastaNodoId = t.HastaNodoId,
                    LongitudM = longitud,
                    PotenciaAguasAbajoKva = potenciaAbajo,
                    CorrienteA = corriente,
                    CaidaTensionV = caidaV,
                    CaidaAcumuladaV = acumDestino,
                    CaidaAcumuladaPorc = acumDestino / _tensionLineaV * 100
                });
            }

            if (caidaAcum.Count > 0)
            {
                var peor = caidaAcum.OrderByDescending(kv => kv.Value).First();
                resultado.NodoMasDesfavorable = peor.Key;
                resultado.CaidaMaximaPorc = peor.Value / _tensionLineaV * 100;
                resultado.CumpleNormativa = resultado.CaidaMaximaPorc <= limiteAdmisiblePorc;
            }
            return resultado;
        }

        /// <summary>Suma de potencias de todos los nodos del subárbol con raíz en nodoId (incluido).</summary>
        private double PotenciaSubarbol(string nodoId, Func<string, double> potenciaNodo)
        {
            double total = 0;
            var visitados = new HashSet<string>();
            var pila = new Stack<string>();
            pila.Push(nodoId);
            // El "padre" del subárbol es el nodo aguas arriba; para no volver, marcamos el camino
            var padres = ReconstruirPadres();
            visitados.Add(padres.TryGetValue(nodoId, out var p) ? p : "");
            while (pila.Count > 0)
            {
                string actual = pila.Pop();
                if (!visitados.Add(actual)) continue;
                total += potenciaNodo(actual);
                foreach (var t in TramosIncidentes(actual))
                {
                    string vecino = t.DesdeNodoId == actual ? t.HastaNodoId : t.DesdeNodoId;
                    if (!visitados.Contains(vecino)) pila.Push(vecino);
                }
            }
            return total;
        }

        private Dictionary<string, string> ReconstruirPadres()
        {
            var padre = new Dictionary<string, string>();
            var raiz = _red.Raiz();
            if (raiz == null) return padre;
            var visitados = new HashSet<string> { raiz.Id };
            var cola = new Queue<string>();
            cola.Enqueue(raiz.Id);
            while (cola.Count > 0)
            {
                string actual = cola.Dequeue();
                foreach (var t in TramosIncidentes(actual))
                {
                    string vecino = t.DesdeNodoId == actual ? t.HastaNodoId : t.DesdeNodoId;
                    if (visitados.Contains(vecino)) continue;
                    padre[vecino] = actual;
                    visitados.Add(vecino);
                    cola.Enqueue(vecino);
                }
            }
            return padre;
        }

        private IEnumerable<Tramo> TramosIncidentes(string nodoId)
            => _red.Tramos.Where(t => t.DesdeNodoId == nodoId || t.HastaNodoId == nodoId);
    }
}
