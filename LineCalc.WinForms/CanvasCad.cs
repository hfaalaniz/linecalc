using LineCalc.Core.Models;
using SkiaSharp;
using SkiaSharp.Views.Desktop;

namespace LineCalc.WinForms
{
    public enum HerramientaCad { Seleccionar, Poste, Transformador, PosteConTrafo, Linea }

    /// <summary>
    /// Control de canvas CAD (SkiaSharp) para dibujar la traza de la línea: postes, transformadores
    /// y tramos (rectos, quiebres 90°, arcos, ramales). Trabaja en coordenadas de mundo (metros) y
    /// aplica una transformación de vista (pan + zoom). La red editada es la fuente de verdad.
    /// </summary>
    public class CanvasCad : SkiaSharp.Views.Desktop.SKControl
    {
        private RedGeometrica _red = new();
        public RedGeometrica Red { get => _red; set { _red = value; RecalcularDistancias(); Invalidate(); } }

        // Distancia de traza (m) desde el nodo de alimentación hasta cada nodo (para etiquetar postes).
        private Dictionary<string, double> _distanciaTraza = new();

        public HerramientaCad Herramienta { get; set; } = HerramientaCad.Seleccionar;

        /// <summary>Vano regla (m): define el tamaño de cada cuadro de la grilla.</summary>
        public double VanoGrillaM { get; set; } = 100;

        /// <summary>Caída de tensión acumulada por nodo (% ), para colorear el canvas. Vacío = sin color.</summary>
        public Dictionary<string, double> CaidaPorNodo { get; set; } = new();

        /// <summary>Muestra los nodos coloreados según su ΔV (mapa de calor).</summary>
        public bool MostrarCaida { get; set; }

        /// <summary>Se dispara cuando la red cambia (para recalcular / refrescar grillas).</summary>
        public event Action? RedModificada;
        /// <summary>Texto de estado (coordenadas, longitud, selección) para la barra inferior.</summary>
        public event Action<string>? Estado;
        /// <summary>Se dispara al seleccionar un nodo (o null) para poblar el panel de propiedades.</summary>
        public event Action<Nodo?>? NodoSeleccionado;
        /// <summary>Se dispara al seleccionar un tramo (o null) para poblar el panel de propiedades.</summary>
        public event Action<Tramo?>? TramoSeleccionado;

        // Vista: mundo (m) -> pantalla (px).  px = (mundo - offset) * zoom
        private float _zoom = 0.1f;          // px por metro
        private SKPoint _offset = new(0, 0);  // metros en la esquina superior izquierda
        private bool _paneando;
        private SKPoint _ultimoMouse;

        // Edición
        private Nodo? _seleccionado;         // nodo "activo" (el que edita el panel de propiedades)
        private Tramo? _tramoSel;            // tramo activo
        private readonly HashSet<Nodo> _nodosSel = new();   // selección múltiple de nodos
        private readonly HashSet<Tramo> _tramosSel = new(); // selección múltiple de tramos
        private Nodo? _origenTramo;   // primer nodo al trazar un tramo
        private bool _arrastrando;
        private Tramo? _tramoManija;         // tramo cuya manija Bézier se está arrastrando
        private int _manijaIndice;           // 1 = control 1, 2 = control 2
        private Nodo? _nodoEtiqueta;         // nodo cuya etiqueta se está arrastrando
        private Tramo? _tramoEtiqueta;       // tramo cuya etiqueta se está arrastrando
        private SKPoint _etiquetaAnclaMundo; // punto base (medio del tramo / centro del nodo) al iniciar drag
        private bool _seleccionandoRect;     // dibujando rectángulo de selección
        private SKPoint _rectInicioPx;       // inicio del rectángulo (pantalla)
        private bool _ajustarAGrilla = true;  // snap de nodos a la grilla del vano
        private bool _snapQuiebre = true;     // snap independiente del vértice del quiebre 90°
        private int _contadorId = 0;

        private const float RadioNodoPx = 8;
        private const float ManijaPx = 6;   // radio de las manijas de control Bézier

        public bool AjustarAGrilla { get => _ajustarAGrilla; set => _ajustarAGrilla = value; }
        public bool SnapQuiebre { get => _snapQuiebre; set => _snapQuiebre = value; }

        public CanvasCad()
        {
            BackColor = System.Drawing.Color.White;
            // Doble búfer: los elementos se ven fluidos y sin parpadeo mientras se arrastran
            // (postes, selección, manijas Bézier) o se hace pan. No forzamos UserPaint para no
            // interferir con el ciclo de render propio de SKControl.
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            UpdateStyles();
            MouseWheel += (_, e) => Zoom(e.Delta > 0 ? 1.15f : 1 / 1.15f, e.Location);
        }

        /// <summary>Fuerza el redibujado (para refrescar tras cambios externos del panel de propiedades).</summary>
        public void Refrescar() { RecalcularDistancias(); Invalidate(); }

        /// <summary>Recalcula distancias y avisa a la UI de que la red cambió.</summary>
        private void NotificarCambio()
        {
            RecalcularDistancias();
            RedModificada?.Invoke();
        }

        /// <summary>Recorre el árbol desde la alimentación y guarda la distancia de traza a cada nodo.</summary>
        private void RecalcularDistancias()
        {
            _distanciaTraza = new Dictionary<string, double>();
            var raiz = _red.Raiz();
            if (raiz == null) return;
            var visit = new HashSet<string> { raiz.Id };
            var cola = new Queue<string>();
            _distanciaTraza[raiz.Id] = 0;
            cola.Enqueue(raiz.Id);
            while (cola.Count > 0)
            {
                string actual = cola.Dequeue();
                foreach (var t in _red.Tramos.Where(t => t.DesdeNodoId == actual || t.HastaNodoId == actual))
                {
                    string vecino = t.DesdeNodoId == actual ? t.HastaNodoId : t.DesdeNodoId;
                    if (!visit.Add(vecino)) continue;
                    _distanciaTraza[vecino] = _distanciaTraza[actual] + _red.LongitudTramoM(t);
                    cola.Enqueue(vecino);
                }
            }
        }

        /// <summary>Distancia de traza (m) desde el poste inicial (alimentación) hasta el nodo indicado,
        /// siguiendo los tramos. Devuelve null si el nodo no es alcanzable desde la alimentación.</summary>
        public double? DistanciaTrazaDe(string nodoId)
            => _distanciaTraza.TryGetValue(nodoId, out double d) ? d : (double?)null;

        // ---------------- Transformaciones mundo<->pantalla ----------------
        private SKPoint MundoAPantalla(double x, double y)
            => new((float)((x - _offset.X) * _zoom), (float)((y - _offset.Y) * _zoom));

        private SKPoint PantallaAMundo(float px, float py)
            => new(px / _zoom + _offset.X, py / _zoom + _offset.Y);

        // ---------------- Posición de etiquetas (con offset reubicable en metros) ----------------
        /// <summary>Posición en pantalla de la etiqueta de longitud de un tramo (punto medio + offset).</summary>
        private SKPoint PosEtiquetaTramo(Tramo t, Nodo a, Nodo b)
        {
            double mx = (a.X + b.X) / 2 + t.EtiquetaDX;
            double my = (a.Y + b.Y) / 2 + t.EtiquetaDY;
            var p = MundoAPantalla(mx, my);
            // Sin offset, se dibuja levemente encima de la línea (comportamiento por defecto)
            if (t.EtiquetaDX == 0 && t.EtiquetaDY == 0) p.Y -= 6;
            return p;
        }

        /// <summary>Posición en pantalla de la etiqueta de un nodo (a su derecha + offset).</summary>
        private SKPoint PosEtiquetaNodo(Nodo n, SKPoint pNodo)
        {
            if (n.EtiquetaDX == 0 && n.EtiquetaDY == 0)
                return new SKPoint(pNodo.X + RadioNodoPx + 6, pNodo.Y - RadioNodoPx);
            var p = MundoAPantalla(n.X + n.EtiquetaDX, n.Y + n.EtiquetaDY);
            return new SKPoint(p.X + RadioNodoPx + 6, p.Y - RadioNodoPx);
        }

        private void Zoom(float factor, System.Drawing.Point centro)
        {
            var antes = PantallaAMundo(centro.X, centro.Y);
            _zoom = Math.Clamp(_zoom * factor, 0.005f, 20f);
            var despues = PantallaAMundo(centro.X, centro.Y);
            _offset = new SKPoint(_offset.X + (antes.X - despues.X), _offset.Y + (antes.Y - despues.Y));
            Invalidate();
        }

        /// <summary>Encaja toda la traza en la vista.</summary>
        public void EncuadrarTodo()
        {
            if (_red.Nodos.Count == 0) { _offset = new SKPoint(-50, -50); _zoom = 0.1f; Invalidate(); return; }
            double minX = _red.Nodos.Min(n => n.X), maxX = _red.Nodos.Max(n => n.X);
            double minY = _red.Nodos.Min(n => n.Y), maxY = _red.Nodos.Max(n => n.Y);
            double anchoM = Math.Max(maxX - minX, 50), altoM = Math.Max(maxY - minY, 50);
            float zx = (float)(Width * 0.85 / anchoM), zy = (float)(Height * 0.85 / altoM);
            _zoom = Math.Clamp(Math.Min(zx, zy), 0.005f, 20f);
            _offset = new SKPoint((float)(minX - anchoM * 0.08), (float)(minY - altoM * 0.08));
            Invalidate();
        }

        // ---------------- Dibujo ----------------
        protected override void OnPaintSurface(SkiaSharp.Views.Desktop.SKPaintSurfaceEventArgs e)
        {
            var canvas = e.Surface.Canvas;
            canvas.Clear(SKColors.White);
            DibujarGrilla(canvas);
            DibujarTramos(canvas);
            DibujarNodos(canvas);
            DibujarRectSeleccion(canvas);
        }

        private void DibujarRectSeleccion(SKCanvas canvas)
        {
            if (!_seleccionandoRect) return;
            var r = SKRect.Create(
                Math.Min(_rectInicioPx.X, _ultimoMouse.X), Math.Min(_rectInicioPx.Y, _ultimoMouse.Y),
                Math.Abs(_ultimoMouse.X - _rectInicioPx.X), Math.Abs(_ultimoMouse.Y - _rectInicioPx.Y));
            using var relleno = new SKPaint { Color = new SKColor(40, 90, 200, 40), Style = SKPaintStyle.Fill };
            using var borde = new SKPaint { Color = new SKColor(40, 90, 200, 180), Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
            canvas.DrawRect(r, relleno);
            canvas.DrawRect(r, borde);
        }

        private void DibujarGrilla(SKCanvas canvas)
        {
            // La grilla representa el vano: cada cuadro = 1 vano regla (VanoGrillaM metros).
            double vano = VanoGrillaM > 0 ? VanoGrillaM : 100;
            // Si al zoom actual el vano queda muy chico, agrupamos varios vanos por línea mayor
            // pero mantenemos siempre líneas menores en el vano exacto cuando son legibles.
            double pasoMenor = vano;
            int agrupa = 1;
            while (pasoMenor * _zoom < 14 && agrupa < 1024) { pasoMenor *= 2; agrupa *= 2; }

            using var penVano = new SKPaint { Color = new SKColor(225, 232, 240), StrokeWidth = 1, IsAntialias = false };
            using var penMayor = new SKPaint { Color = new SKColor(200, 210, 225), StrokeWidth = 1.3f };
            using var penEje = new SKPaint { Color = new SKColor(160, 170, 190), StrokeWidth = 1.8f };

            var esqSup = PantallaAMundo(0, 0);
            var esqInf = PantallaAMundo(Width, Height);

            // Líneas del vano (menores) solo si son legibles
            bool dibujarMenores = vano * _zoom >= 8;
            if (dibujarMenores)
            {
                double x0 = Math.Floor(esqSup.X / vano) * vano;
                double y0 = Math.Floor(esqSup.Y / vano) * vano;
                for (double x = x0; x <= esqInf.X; x += vano)
                { var p = MundoAPantalla(x, 0); canvas.DrawLine(p.X, 0, p.X, Height, penVano); }
                for (double y = y0; y <= esqInf.Y; y += vano)
                { var p = MundoAPantalla(0, y); canvas.DrawLine(0, p.Y, Width, p.Y, penVano); }
            }

            // Líneas mayores (cada 'agrupa' vanos) y ejes
            double xm0 = Math.Floor(esqSup.X / pasoMenor) * pasoMenor;
            double ym0 = Math.Floor(esqSup.Y / pasoMenor) * pasoMenor;
            for (double x = xm0; x <= esqInf.X; x += pasoMenor)
            { var p = MundoAPantalla(x, 0); canvas.DrawLine(p.X, 0, p.X, Height, Math.Abs(x) < 1e-6 ? penEje : penMayor); }
            for (double y = ym0; y <= esqInf.Y; y += pasoMenor)
            { var p = MundoAPantalla(0, y); canvas.DrawLine(0, p.Y, Width, p.Y, Math.Abs(y) < 1e-6 ? penEje : penMayor); }

            using var txt = new SKPaint { Color = new SKColor(120, 120, 135), IsAntialias = true };
            using var font11 = new SKFont { Size = 11 };
            string leyenda = agrupa > 1
                ? $"Grilla: 1 cuadro = 1 vano ({vano:0.#} m) · línea mayor = {agrupa} vanos   |   Zoom {_zoom:0.###} px/m"
                : $"Grilla: 1 cuadro = 1 vano ({vano:0.#} m)   |   Zoom {_zoom:0.###} px/m";
            canvas.DrawText(leyenda, 8, Height - 8, SKTextAlign.Left, font11, txt);
        }

        private void DibujarTramos(SKCanvas canvas)
        {
            using var txt = new SKPaint { Color = new SKColor(90, 90, 100), IsAntialias = true };
            using var font = new SKFont { Size = 11 };

            foreach (var t in _red.Tramos)
            {
                var a = _red.BuscarNodo(t.DesdeNodoId);
                var b = _red.BuscarNodo(t.HastaNodoId);
                if (a == null || b == null) continue;
                var pa = MundoAPantalla(a.X, a.Y);
                var pb = MundoAPantalla(b.X, b.Y);
                bool sel = t == _tramoSel || _tramosSel.Contains(t);

                using var lapiz = LapizTramo(t, sel);

                switch (t.Tipo)
                {
                    case TipoTramo.Curva90:
                        // Quiebre en L: dos catetos ortogonales pasando por un vértice intermedio.
                        double vx = b.X, vy = a.Y;
                        if (_snapQuiebre) { var (gx, gy) = SnapGrilla(vx, vy); vx = gx; vy = gy; }
                        var vertice = MundoAPantalla(vx, vy);
                        canvas.DrawLine(pa.X, pa.Y, vertice.X, vertice.Y, lapiz);
                        canvas.DrawLine(vertice.X, vertice.Y, pb.X, pb.Y, lapiz);
                        break;
                    case TipoTramo.Bezier:
                        DibujarBezier(canvas, t, lapiz, sel);
                        break;
                    default:
                        canvas.DrawLine(pa.X, pa.Y, pb.X, pb.Y, lapiz);
                        break;
                }

                // Etiqueta con la longitud real del tramo (reubicable: offset en metros)
                double longitud = _red.LongitudTramoM(t);
                var posEtiq = PosEtiquetaTramo(t, a, b);
                canvas.DrawText($"{longitud:0} m", posEtiq.X, posEtiq.Y, SKTextAlign.Left, font, txt);
            }

            // Previsualización del tramo en curso
            if (_origenTramo != null && EsHerramientaTramo())
            {
                var po = MundoAPantalla(_origenTramo.X, _origenTramo.Y);
                using var penPrev = new SKPaint { Color = new SKColor(150, 150, 150), StrokeWidth = 1.5f, PathEffect = SKPathEffect.CreateDash(new float[] { 6, 4 }, 0), IsAntialias = true };
                canvas.DrawLine(po.X, po.Y, _ultimoMouse.X, _ultimoMouse.Y, penPrev);
            }
        }

        /// <summary>Lápiz del tramo según su color/estilo, o el resaltado rojo si está seleccionado.</summary>
        private SKPaint LapizTramo(Tramo t, bool seleccionado)
        {
            var color = seleccionado ? new SKColor(230, 40, 40) : ColorTramo(t);
            var pen = new SKPaint { Color = color, StrokeWidth = seleccionado ? 4f : 2.5f, IsAntialias = true, Style = SKPaintStyle.Stroke };
            pen.PathEffect = t.Estilo switch
            {
                EstiloTrazo.Punteado => SKPathEffect.CreateDash(new float[] { 2, 4 }, 0),
                EstiloTrazo.Guiones => SKPathEffect.CreateDash(new float[] { 10, 6 }, 0),
                _ => null
            };
            return pen;
        }

        /// <summary>Color del tramo: el ColorHex explícito, o un color por tipo de línea eléctrica.</summary>
        private static SKColor ColorTramo(Tramo t)
        {
            if (!string.IsNullOrWhiteSpace(t.ColorHex) && SKColor.TryParse(t.ColorHex, out var c)) return c;
            return t.TipoLinea switch
            {
                TipoLinea.MediaTension => new SKColor(40, 90, 200),   // azul
                TipoLinea.BajaTension => new SKColor(40, 160, 70),    // verde
                TipoLinea.Acometida => new SKColor(200, 130, 20),     // naranja
                _ => new SKColor(40, 90, 200)
            };
        }

        private void DibujarBezier(SKCanvas canvas, Tramo t, SKPaint pen, bool seleccionado)
        {
            var cp = _red.PuntosControlBezier(t);
            if (cp.Length < 4) return;
            var p0 = MundoAPantalla(cp[0].x, cp[0].y);
            var p1 = MundoAPantalla(cp[1].x, cp[1].y);
            var p2 = MundoAPantalla(cp[2].x, cp[2].y);
            var p3 = MundoAPantalla(cp[3].x, cp[3].y);

            var builder = new SKPathBuilder();
            builder.MoveTo(p0);
            builder.CubicTo(p1, p2, p3);
            using var path = builder.Snapshot();
            canvas.DrawPath(path, pen);

            // Manijas de control (solo si el tramo está seleccionado): líneas guía + puntos arrastrables
            if (seleccionado)
            {
                using var guia = new SKPaint { Color = new SKColor(150, 150, 160), StrokeWidth = 1, IsAntialias = true, PathEffect = SKPathEffect.CreateDash(new float[] { 3, 3 }, 0) };
                canvas.DrawLine(p0, p1, guia);
                canvas.DrawLine(p3, p2, guia);
                using var manija = new SKPaint { Color = new SKColor(230, 120, 20), IsAntialias = true, Style = SKPaintStyle.Fill };
                using var borde = new SKPaint { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
                foreach (var m in new[] { p1, p2 })
                {
                    canvas.DrawCircle(m.X, m.Y, ManijaPx, manija);
                    canvas.DrawCircle(m.X, m.Y, ManijaPx, borde);
                }
            }
        }

        private void DibujarNodos(SKCanvas canvas)
        {
            using var txt = new SKPaint { Color = SKColors.Black, IsAntialias = true };
            using var font = new SKFont { Size = 12 };
            bool heat = MostrarCaida && CaidaPorNodo.Count > 0;
            double caidaMax = heat ? Math.Max(0.001, CaidaPorNodo.Values.Max()) : 1;

            using var recuadro = new SKPaint { Color = new SKColor(230, 40, 40), StrokeWidth = 1.6f, IsAntialias = true, Style = SKPaintStyle.Stroke, PathEffect = SKPathEffect.CreateDash(new float[] { 4, 3 }, 0) };

            foreach (var n in _red.Nodos)
            {
                var p = MundoAPantalla(n.X, n.Y);
                SKColor color = heat && CaidaPorNodo.TryGetValue(n.Id, out double dv)
                    ? ColorCaida(dv, caidaMax)
                    : ColorNodo(n.Tipo);
                using var fill = new SKPaint { Color = color, IsAntialias = true, Style = SKPaintStyle.Fill };
                using var borde = new SKPaint { Color = SKColors.Black, StrokeWidth = 1.5f, IsAntialias = true, Style = SKPaintStyle.Stroke };

                if (n.TransformadorId != null)
                {
                    var rect = new SKRect(p.X - RadioNodoPx, p.Y - RadioNodoPx, p.X + RadioNodoPx, p.Y + RadioNodoPx);
                    canvas.DrawRect(rect, fill);
                    canvas.DrawRect(rect, borde);
                }
                else
                {
                    canvas.DrawCircle(p.X, p.Y, RadioNodoPx, fill);
                    canvas.DrawCircle(p.X, p.Y, RadioNodoPx, borde);
                }

                // Recuadro de selección alrededor del elemento seleccionado
                if (_nodosSel.Contains(n) || n == _seleccionado)
                {
                    float m = RadioNodoPx + 5;
                    canvas.DrawRect(new SKRect(p.X - m, p.Y - m, p.X + m, p.Y + m), recuadro);
                }

                string etiqueta = n.TransformadorId != null ? $"{n.Id} [{n.TransformadorId}]" : n.Id;
                if (_distanciaTraza.TryGetValue(n.Id, out double dist))
                    etiqueta += $"  ({dist:0} m)";
                if (heat && CaidaPorNodo.TryGetValue(n.Id, out double dvn))
                    etiqueta += $"  ΔV={dvn:0.##}%";
                var posEtiqNodo = PosEtiquetaNodo(n, p);
                canvas.DrawText(etiqueta, posEtiqNodo.X, posEtiqNodo.Y, SKTextAlign.Left, font, txt);
            }

            if (heat) DibujarLeyendaCaida(canvas, caidaMax);
        }

        /// <summary>Mapa de calor verde→amarillo→rojo según la fracción de caída respecto al máximo.</summary>
        private static SKColor ColorCaida(double dv, double dvMax)
        {
            double t = Math.Clamp(dv / dvMax, 0, 1);
            byte r, g;
            if (t < 0.5) { r = (byte)(2 * t * 255); g = 200; }        // verde -> amarillo
            else { r = 230; g = (byte)(200 * (1 - (t - 0.5) * 2)); }  // amarillo -> rojo
            return new SKColor(r, g, 40);
        }

        private void DibujarLeyendaCaida(SKCanvas canvas, double dvMax)
        {
            using var txt = new SKPaint { Color = new SKColor(80, 80, 90), IsAntialias = true };
            using var font = new SKFont { Size = 11 };
            float x = Width - 190, y = 14;
            using var borde = new SKPaint { Color = new SKColor(200, 200, 205), Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
            for (int i = 0; i <= 100; i++)
            {
                using var c = new SKPaint { Color = ColorCaida(i / 100.0 * dvMax, dvMax) };
                canvas.DrawRect(x + i * 1.4f, y, 1.6f, 12, c);
            }
            canvas.DrawRect(x, y, 140, 12, borde);
            canvas.DrawText("ΔV: 0%", x, y + 26, SKTextAlign.Left, font, txt);
            canvas.DrawText($"{dvMax:0.##}%", x + 100, y + 26, SKTextAlign.Left, font, txt);
        }

        private static SKColor ColorNodo(TipoNodo tipo) => tipo switch
        {
            TipoNodo.Alimentacion => new SKColor(40, 170, 60),
            TipoNodo.Angulo => new SKColor(230, 160, 30),
            TipoNodo.Retencion => new SKColor(210, 90, 30),
            TipoNodo.Derivacion => new SKColor(150, 60, 200),
            TipoNodo.Terminal => new SKColor(200, 60, 60),
            _ => new SKColor(90, 130, 210),
        };

        // ---------------- Interacción ----------------
        private bool EsHerramientaTramo()
            => Herramienta is HerramientaCad.Linea;

        private Nodo? NodoEn(float px, float py)
        {
            foreach (var n in _red.Nodos)
            {
                var p = MundoAPantalla(n.X, n.Y);
                if (Math.Abs(p.X - px) <= RadioNodoPx + 2 && Math.Abs(p.Y - py) <= RadioNodoPx + 2) return n;
            }
            return null;
        }

        /// <summary>
        /// ¿El cursor cae sobre la etiqueta de un elemento YA seleccionado? Si es así, inicia su arrastre.
        /// Solo se capturan etiquetas de elementos seleccionados, para que el primer clic sobre una línea
        /// seleccione el tramo (y muestre sus propiedades) en vez de arrastrar la etiqueta que la tapa.
        /// </summary>
        private bool DetectarEtiqueta(float px, float py)
        {
            using var font = new SKFont { Size = 12 };
            using var font11 = new SKFont { Size = 11 };
            const float alto = 14;

            // Etiqueta del nodo seleccionado
            if (_seleccionado != null)
            {
                var n = _seleccionado;
                var pNodo = MundoAPantalla(n.X, n.Y);
                var pos = PosEtiquetaNodo(n, pNodo);
                string etiqueta = n.TransformadorId != null ? $"{n.Id} [{n.TransformadorId}]" : n.Id;
                if (_distanciaTraza.TryGetValue(n.Id, out double dist)) etiqueta += $"  ({dist:0} m)";
                float ancho = font.MeasureText(etiqueta);
                if (px >= pos.X - 2 && px <= pos.X + ancho + 2 && py >= pos.Y - alto && py <= pos.Y + 4)
                {
                    _nodoEtiqueta = n;
                    _etiquetaAnclaMundo = new SKPoint((float)n.X, (float)n.Y);
                    return true;
                }
            }
            // Etiqueta de longitud del tramo seleccionado
            if (_tramoSel != null)
            {
                var t = _tramoSel;
                var a = _red.BuscarNodo(t.DesdeNodoId); var b = _red.BuscarNodo(t.HastaNodoId);
                if (a != null && b != null)
                {
                    var pos = PosEtiquetaTramo(t, a, b);
                    float ancho = font11.MeasureText($"{_red.LongitudTramoM(t):0} m");
                    if (px >= pos.X - 2 && px <= pos.X + ancho + 2 && py >= pos.Y - alto && py <= pos.Y + 4)
                    {
                        _tramoEtiqueta = t;
                        _etiquetaAnclaMundo = new SKPoint((float)((a.X + b.X) / 2), (float)((a.Y + b.Y) / 2));
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>¿El cursor está sobre una manija de control Bézier del tramo? Devuelve 1, 2 o null.</summary>
        private int? DetectarManija(float px, float py, Tramo t)
        {
            var cp = _red.PuntosControlBezier(t);
            if (cp.Length < 4) return null;
            var m1 = MundoAPantalla(cp[1].x, cp[1].y);
            var m2 = MundoAPantalla(cp[2].x, cp[2].y);
            float tol = ManijaPx + 3;
            if (Math.Abs(m1.X - px) <= tol && Math.Abs(m1.Y - py) <= tol) return 1;
            if (Math.Abs(m2.X - px) <= tol && Math.Abs(m2.Y - py) <= tol) return 2;
            return null;
        }

        /// <summary>Actualiza los offsets (tangente/normal) del punto de control arrastrado.</summary>
        private void ActualizarManija(Tramo t, int indice, float px, float py)
        {
            var a = _red.BuscarNodo(t.DesdeNodoId);
            var b = _red.BuscarNodo(t.HastaNodoId);
            if (a == null || b == null) return;
            var mundo = PantallaAMundo(px, py);
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 < 1e-9) return;
            double len = Math.Sqrt(len2);
            // Proyección sobre la cuerda (fracción) y componente perpendicular (normal, en metros)
            double vx = mundo.X - a.X, vy = mundo.Y - a.Y;
            double frac = (vx * dx + vy * dy) / len2;
            double normal = (vx * (-dy) + vy * dx) / len;   // signo según la normal (-dy, dx)
            if (indice == 1) { t.Ctrl1TangenteFrac = frac; t.Ctrl1NormalM = normal; }
            else { t.Ctrl2TangenteFrac = frac; t.Ctrl2NormalM = normal; }
        }

        /// <summary>Tramo bajo el cursor (por cercanía a su segmento), o null.</summary>
        private Tramo? TramoEn(float px, float py)
        {
            const float tol = 6;
            foreach (var t in _red.Tramos)
            {
                var a = _red.BuscarNodo(t.DesdeNodoId);
                var b = _red.BuscarNodo(t.HastaNodoId);
                if (a == null || b == null) continue;
                var pa = MundoAPantalla(a.X, a.Y);
                var pb = MundoAPantalla(b.X, b.Y);
                if (t.Tipo == TipoTramo.Curva90)
                {
                    var v = MundoAPantalla(b.X, a.Y);
                    if (DistPuntoSegmento(px, py, pa, v) <= tol || DistPuntoSegmento(px, py, v, pb) <= tol) return t;
                }
                else if (DistPuntoSegmento(px, py, pa, pb) <= tol) return t;
            }
            return null;
        }

        private static float DistPuntoSegmento(float px, float py, SKPoint a, SKPoint b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len2 = dx * dx + dy * dy;
            if (len2 < 1e-6f) return (float)Math.Sqrt((px - a.X) * (px - a.X) + (py - a.Y) * (py - a.Y));
            float u = Math.Clamp(((px - a.X) * dx + (py - a.Y) * dy) / len2, 0, 1);
            float cx = a.X + u * dx, cy = a.Y + u * dy;
            return (float)Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        }

        private void SeleccionarNodo(Nodo? n)
        {
            _nodosSel.Clear();
            _tramosSel.Clear();
            _tramoSel = null;
            _seleccionado = n;
            if (n != null) _nodosSel.Add(n);
            // Emitir solo el evento relevante: mostrar el nodo, o vaciar si es null.
            // (No llamar TramoSeleccionado(null) después: vaciaría la ficha del nodo recién mostrada.)
            NodoSeleccionado?.Invoke(n);
            Invalidate();
        }

        private void SeleccionarTramo(Tramo? t)
        {
            _nodosSel.Clear();
            _tramosSel.Clear();
            _seleccionado = null;
            _tramoSel = t;
            if (t != null) _tramosSel.Add(t);
            TramoSeleccionado?.Invoke(t);
            Invalidate();
        }

        private void AlternarNodoEnSeleccion(Nodo n)
        {
            if (!_nodosSel.Remove(n)) _nodosSel.Add(n);
            _seleccionado = _nodosSel.LastOrDefault();
            NodoSeleccionado?.Invoke(_nodosSel.Count == 1 ? _seleccionado : null);
            Invalidate();
        }

        private void AlternarTramoEnSeleccion(Tramo t)
        {
            if (!_tramosSel.Remove(t)) _tramosSel.Add(t);
            _tramoSel = _tramosSel.LastOrDefault();
            TramoSeleccionado?.Invoke(_tramosSel.Count == 1 ? _tramoSel : null);
            Invalidate();
        }

        private void LimpiarSeleccion()
        {
            _nodosSel.Clear();
            _tramosSel.Clear();
            _seleccionado = null;
            _tramoSel = null;
            NodoSeleccionado?.Invoke(null);
            TramoSeleccionado?.Invoke(null);
            Invalidate();
        }

        /// <summary>Cantidad de elementos seleccionados (nodos + tramos).</summary>
        public int CantidadSeleccion => _nodosSel.Count + _tramosSel.Count;

        /// <summary>Borra todos los elementos seleccionados (nodos y tramos). Al borrar un nodo,
        /// se eliminan también los tramos incidentes.</summary>
        public void BorrarSeleccion()
        {
            if (_nodosSel.Count == 0 && _tramosSel.Count == 0) return;
            foreach (var t in _tramosSel.ToList()) _red.Tramos.Remove(t);
            foreach (var n in _nodosSel.ToList())
            {
                _red.Tramos.RemoveAll(t => t.DesdeNodoId == n.Id || t.HastaNodoId == n.Id);
                _red.Nodos.Remove(n);
            }
            LimpiarSeleccion();
            NotificarCambio();
            Invalidate();
        }

        /// <summary>Ajusta una coordenada de mundo a la intersección de grilla más cercana (paso = vano).</summary>
        private (double x, double y) SnapGrilla(double x, double y)
        {
            if (!_ajustarAGrilla || VanoGrillaM <= 0) return (Math.Round(x, 1), Math.Round(y, 1));
            double v = VanoGrillaM;
            return (Math.Round(x / v) * v, Math.Round(y / v) * v);
        }

        private string NuevoId(string prefijo)
        {
            string id;
            do { id = $"{prefijo}{++_contadorId}"; } while (_red.BuscarNodo(id) != null);
            return id;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            _ultimoMouse = new SKPoint(e.X, e.Y);

            if (e.Button == MouseButtons.Middle || (e.Button == MouseButtons.Left && ModifierKeys == Keys.Space))
            {
                _paneando = true; return;
            }

            if (e.Button == MouseButtons.Left)
            {
                var nodoClic = NodoEn(e.X, e.Y);
                switch (Herramienta)
                {
                    case HerramientaCad.Seleccionar:
                        bool aditivo = ModifierKeys == Keys.Control;
                        // Prioridad 1: una etiqueta de texto bajo el cursor se arrastra para reubicarla
                        if (DetectarEtiqueta(e.X, e.Y)) break;
                        // Prioridad 2: manija Bézier del tramo seleccionado
                        if (_tramoSel?.Tipo == TipoTramo.Bezier && DetectarManija(e.X, e.Y, _tramoSel) is int idx)
                        {
                            _tramoManija = _tramoSel;
                            _manijaIndice = idx;
                            break;
                        }
                        if (nodoClic != null)
                        {
                            if (aditivo) AlternarNodoEnSeleccion(nodoClic);
                            else if (!_nodosSel.Contains(nodoClic)) SeleccionarNodo(nodoClic);
                            _arrastrando = true;   // permite mover toda la selección
                        }
                        else
                        {
                            var tramoClic = TramoEn(e.X, e.Y);
                            if (tramoClic != null)
                            {
                                if (aditivo) AlternarTramoEnSeleccion(tramoClic);
                                else SeleccionarTramo(tramoClic);
                            }
                            else
                            {
                                if (!aditivo) LimpiarSeleccion();
                                // Iniciar rectángulo de selección
                                _seleccionandoRect = true;
                                _rectInicioPx = new SKPoint(e.X, e.Y);
                            }
                        }
                        break;

                    case HerramientaCad.Poste:
                        CrearNodo(e.X, e.Y, _red.Nodos.Count == 0 ? TipoNodo.Alimentacion : TipoNodo.Suspension, null);
                        break;

                    case HerramientaCad.Transformador:
                        if (nodoClic != null) { AsignarTrafo(nodoClic); SeleccionarNodo(nodoClic); }
                        else { var nt = CrearNodo(e.X, e.Y, TipoNodo.Terminal, NuevoId("T")); SeleccionarNodo(nt); }
                        break;

                    case HerramientaCad.PosteConTrafo:
                        // Crea un poste nuevo con transformador asignado en un solo paso.
                        // Si hay red, la estructura es de derivación/terminal según su conectividad.
                        var np = CrearNodo(e.X, e.Y, _red.Nodos.Count == 0 ? TipoNodo.Alimentacion : TipoNodo.Terminal, NuevoId("T"));
                        SeleccionarNodo(np); // abre el panel para editar ZET / tipo de subestación al instante
                        break;

                    default: // herramientas de trazado
                        ManejarTrazado(nodoClic, e.X, e.Y);
                        break;
                }
                Invalidate();
            }
        }

        private void ManejarTrazado(Nodo? nodoClic, float px, float py)
        {
            // El origen puede ser un nodo existente o uno nuevo creado al vuelo.
            if (_origenTramo == null)
            {
                _origenTramo = nodoClic ?? CrearNodo(px, py, _red.Nodos.Count == 0 ? TipoNodo.Alimentacion : TipoNodo.Suspension, null, notificar: false);
                return;
            }
            var destino = nodoClic ?? CrearNodo(px, py, TipoNodo.Terminal, null, notificar: false);
            if (destino == _origenTramo) { _origenTramo = null; return; }

            // La herramienta "Línea" traza un tramo recto. El tipo (Recta/Quiebre/Bézier) y la
            // condición de ramal se ajustan luego desde el panel de propiedades del tramo.
            var tramo = new Tramo { DesdeNodoId = _origenTramo.Id, HastaNodoId = destino.Id, Tipo = TipoTramo.Recta };
            _red.Tramos.Add(tramo);

            // Si el origen ya tenía otros tramos, ahora es un punto de derivación (ramal automático).
            if (_red.TramosDesde(_origenTramo.Id).Count() + _red.Tramos.Count(t => t.HastaNodoId == _origenTramo.Id) > 1
                && _origenTramo.Tipo is TipoNodo.Suspension or TipoNodo.Terminal)
                _origenTramo.Tipo = TipoNodo.Derivacion;

            // Encadenar: el destino queda como nuevo origen para seguir trazando la poligonal.
            _origenTramo = destino;
            SeleccionarTramo(tramo);   // muestra el tramo recién creado en propiedades
            NotificarCambio();
        }

        private Nodo CrearNodo(float px, float py, TipoNodo tipo, string? trafoId, bool notificar = true)
        {
            var m = PantallaAMundo(px, py);
            var (sx, sy) = SnapGrilla(m.X, m.Y);
            var nodo = new Nodo { Id = NuevoId("N"), X = sx, Y = sy, Tipo = tipo, TransformadorId = trafoId };
            _red.Nodos.Add(nodo);
            _seleccionado = nodo;
            if (notificar) NotificarCambio();
            return nodo;
        }

        private void AsignarTrafo(Nodo nodo)
        {
            nodo.TransformadorId ??= NuevoId("T");
            if (nodo.Tipo == TipoNodo.Suspension) nodo.Tipo = TipoNodo.Terminal;
            NotificarCambio();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var mundo = PantallaAMundo(e.X, e.Y);

            if (_paneando)
            {
                _offset = new SKPoint(_offset.X - (e.X - _ultimoMouse.X) / _zoom, _offset.Y - (e.Y - _ultimoMouse.Y) / _zoom);
                _ultimoMouse = new SKPoint(e.X, e.Y);
                Invalidate();
                return;
            }
            if (_tramoManija != null)
            {
                ActualizarManija(_tramoManija, _manijaIndice, e.X, e.Y);
                _ultimoMouse = new SKPoint(e.X, e.Y);
                Invalidate();
                NotificarCambio();
                if (_tramoSel != null) TramoSeleccionado?.Invoke(_tramoSel); // refrescar longitud en el panel
                return;
            }
            if (_nodoEtiqueta != null || _tramoEtiqueta != null)
            {
                // La etiqueta sigue al cursor: offset = (posición del mouse en mundo) − ancla base
                double dxm = mundo.X - _etiquetaAnclaMundo.X;
                double dym = mundo.Y - _etiquetaAnclaMundo.Y;
                if (_nodoEtiqueta != null) { _nodoEtiqueta.EtiquetaDX = dxm; _nodoEtiqueta.EtiquetaDY = dym; }
                if (_tramoEtiqueta != null) { _tramoEtiqueta.EtiquetaDX = dxm; _tramoEtiqueta.EtiquetaDY = dym; }
                _ultimoMouse = new SKPoint(e.X, e.Y);
                Invalidate();
                return;
            }
            if (_arrastrando && _seleccionado != null)
            {
                // Posición destino del nodo activo (con o sin snap); los demás seleccionados
                // se mueven por el mismo delta para arrastrar la selección como bloque.
                double nx, ny;
                if (ModifierKeys == Keys.Shift) { nx = Math.Round(mundo.X, 1); ny = Math.Round(mundo.Y, 1); }
                else { var (sx, sy) = SnapGrilla(mundo.X, mundo.Y); nx = sx; ny = sy; }
                double dx = nx - _seleccionado.X, dy = ny - _seleccionado.Y;
                if (_nodosSel.Count > 1)
                    foreach (var n in _nodosSel) { n.X += dx; n.Y += dy; }
                else { _seleccionado.X = nx; _seleccionado.Y = ny; }
                NotificarCambio();  // recalcula distancias primero...
                NodoSeleccionado?.Invoke(_nodosSel.Count == 1 ? _seleccionado : null); // ...y refresca el panel con la distancia nueva
                Invalidate();
            }
            else if (_seleccionandoRect) Invalidate();
            _ultimoMouse = new SKPoint(e.X, e.Y);
            if (EsHerramientaTramo() && _origenTramo != null) Invalidate();

            Estado?.Invoke($"X={mundo.X:0.#} m  Y={mundo.Y:0.#} m   |   Nodos: {_red.Nodos.Count}  Tramos: {_red.Tramos.Count}  Longitud: {_red.LongitudTotalM() / 1000:0.###} km");
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_seleccionandoRect)
            {
                FinalizarRectSeleccion();
                _seleccionandoRect = false;
                Invalidate();
            }
            _paneando = false;
            _arrastrando = false;
            _tramoManija = null;
            _nodoEtiqueta = null;
            _tramoEtiqueta = null;
        }

        /// <summary>Agrega a la selección todos los nodos y tramos contenidos en el rectángulo.</summary>
        private void FinalizarRectSeleccion()
        {
            var r = SKRect.Create(
                Math.Min(_rectInicioPx.X, _ultimoMouse.X), Math.Min(_rectInicioPx.Y, _ultimoMouse.Y),
                Math.Abs(_ultimoMouse.X - _rectInicioPx.X), Math.Abs(_ultimoMouse.Y - _rectInicioPx.Y));
            // Un clic sin arrastre (rectángulo minúsculo) no selecciona nada
            if (r.Width < 3 && r.Height < 3) return;

            foreach (var n in _red.Nodos)
            {
                var p = MundoAPantalla(n.X, n.Y);
                if (r.Contains(p.X, p.Y)) _nodosSel.Add(n);
            }
            // Tramos cuyos dos extremos caen dentro del rectángulo
            foreach (var t in _red.Tramos)
            {
                var a = _red.BuscarNodo(t.DesdeNodoId);
                var b = _red.BuscarNodo(t.HastaNodoId);
                if (a == null || b == null) continue;
                var pa = MundoAPantalla(a.X, a.Y);
                var pb = MundoAPantalla(b.X, b.Y);
                if (r.Contains(pa.X, pa.Y) && r.Contains(pb.X, pb.Y)) _tramosSel.Add(t);
            }
            _seleccionado = _nodosSel.LastOrDefault();
            _tramoSel = _tramosSel.LastOrDefault();
            NodoSeleccionado?.Invoke(_nodosSel.Count == 1 ? _seleccionado : null);
            TramoSeleccionado?.Invoke(_tramosSel.Count == 1 && _nodosSel.Count == 0 ? _tramoSel : null);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { _origenTramo = null; LimpiarSeleccion(); }
            if (e.KeyCode == Keys.Delete) BorrarSeleccion();
            if (e.KeyCode == Keys.A && e.Control) { SeleccionarTodo(); }
        }

        private void SeleccionarTodo()
        {
            _nodosSel.Clear(); _tramosSel.Clear();
            foreach (var n in _red.Nodos) _nodosSel.Add(n);
            foreach (var t in _red.Tramos) _tramosSel.Add(t);
            _seleccionado = null; _tramoSel = null;
            NodoSeleccionado?.Invoke(null); TramoSeleccionado?.Invoke(null);
            Invalidate();
        }

        public Nodo? Seleccionado => _seleccionado;
    }
}
