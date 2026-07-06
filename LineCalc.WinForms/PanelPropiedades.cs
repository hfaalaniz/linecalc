using LineCalc.Core.Models;

namespace LineCalc.WinForms
{
    /// <summary>
    /// Panel lateral que edita las propiedades del nodo o tramo seleccionado en el canvas.
    /// Los cambios se aplican en vivo sobre la red y disparan <see cref="Cambiado"/>.
    /// </summary>
    public class PanelPropiedades : Panel
    {
        private RedGeometrica _red;
        private List<Transformador> _transformadores;
        private Nodo? _nodo;
        private Tramo? _tramo;
        private Transformador? _trafoActual;
        private bool _cargando;   // evita reentrancia al poblar los controles

        public event Action? Cambiado;

        /// <summary>Función que devuelve la distancia de traza (m) desde el poste inicial hasta un nodo (o null).</summary>
        public Func<string, double?>? ProveedorDistancia { get; set; }

        private readonly Label _titulo = new() { Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI", 10, FontStyle.Bold), Padding = new Padding(8, 5, 0, 0) };
        private readonly TableLayoutPanel _tabla = new()
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(8),
            AutoScroll = true,
            // Solo scroll vertical: la columna de controles se ajusta al ancho disponible.
            HorizontalScroll = { Enabled = false, Visible = false }
        };

        // Controles de nodo (se anclan al ancho de la columna, sin ancho fijo, para evitar scroll horizontal)
        private readonly TextBox _txtId = new() { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly NumericUpDown _numX = new() { DecimalPlaces = 1, Minimum = -1_000_000, Maximum = 1_000_000, Dock = DockStyle.Fill };
        private readonly NumericUpDown _numY = new() { DecimalPlaces = 1, Minimum = -1_000_000, Maximum = 1_000_000, Dock = DockStyle.Fill };
        private readonly ComboBox _cmbTipoNodo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly NumericUpDown _numAltura = new() { DecimalPlaces = 1, Minimum = 5, Maximum = 40, Value = 12, Dock = DockStyle.Fill };
        private readonly TextBox _txtTrafo = new() { Dock = DockStyle.Fill };

        // Datos de la subestación (solo si el nodo tiene transformador)
        private readonly TextBox _txtZet = new() { Dock = DockStyle.Fill };
        private readonly ComboBox _cmbSubestacion = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };

        // Controles de tramo
        private readonly ComboBox _cmbTipoTramo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox _cmbTipoLinea = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox _cmbDisposicion = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly ComboBox _cmbEstilo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly TextBox _txtColor = new() { Dock = DockStyle.Fill };
        private readonly Button _btnColor = new() { Text = "…", Width = 28, Dock = DockStyle.Right };
        private readonly NumericUpDown _numCurva1 = new() { DecimalPlaces = 1, Minimum = -100000, Maximum = 100000, Dock = DockStyle.Fill };
        private readonly NumericUpDown _numCurva2 = new() { DecimalPlaces = 1, Minimum = -100000, Maximum = 100000, Dock = DockStyle.Fill };
        private readonly CheckBox _chkRamal = new() { Text = "Origen es derivación (ramal)", AutoSize = true, Dock = DockStyle.Fill };
        private readonly Label _lblLongitud = new() { AutoSize = true, Padding = new Padding(0, 4, 0, 0) };
        private readonly Label _lblConductores = new() { AutoSize = true, Padding = new Padding(0, 4, 0, 0) };

        public PanelPropiedades(RedGeometrica red, List<Transformador> transformadores)
        {
            _red = red;
            _transformadores = transformadores;
            Width = 260;
            _cmbTipoNodo.DataSource = Enum.GetValues(typeof(TipoNodo));
            _cmbTipoTramo.DataSource = Enum.GetValues(typeof(TipoTramo));
            _cmbSubestacion.DataSource = Enum.GetValues(typeof(TipoSubestacion));
            _cmbTipoLinea.DataSource = Enum.GetValues(typeof(TipoLinea));
            _cmbDisposicion.DataSource = Enum.GetValues(typeof(DisposicionConductores));
            _cmbEstilo.DataSource = Enum.GetValues(typeof(EstiloTrazo));

            // Columna 0: etiquetas ajustadas a su texto. Columna 1: controles ocupan el resto del ancho.
            _tabla.ColumnStyles.Clear();
            _tabla.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            Controls.Add(_tabla);
            Controls.Add(_titulo);

            _numX.ValueChanged += (_, _) => AplicarNodo();
            _numY.ValueChanged += (_, _) => AplicarNodo();
            _cmbTipoNodo.SelectedIndexChanged += (_, _) => AplicarNodo();
            _numAltura.ValueChanged += (_, _) => AplicarNodo();
            _txtTrafo.TextChanged += (_, _) => AplicarNodo();
            _txtZet.TextChanged += (_, _) => AplicarTrafo();
            _cmbSubestacion.SelectedIndexChanged += (_, _) => AplicarTrafo();
            _cmbTipoTramo.SelectedIndexChanged += (_, _) => AplicarTramo();
            _cmbTipoLinea.SelectedIndexChanged += (_, _) => AplicarTramo();
            _cmbDisposicion.SelectedIndexChanged += (_, _) => AplicarTramo();
            _cmbEstilo.SelectedIndexChanged += (_, _) => AplicarTramo();
            _txtColor.TextChanged += (_, _) => AplicarTramo();
            _numCurva1.ValueChanged += (_, _) => AplicarTramo();
            _numCurva2.ValueChanged += (_, _) => AplicarTramo();
            _chkRamal.CheckedChanged += (_, _) => AplicarTramo();
            _btnColor.Click += (_, _) => ElegirColor();

            // Al cambiar el ancho del panel (flotante/estrecho), re-ajustar el wrap de las notas.
            _tabla.ClientSizeChanged += (_, _) => AjustarWrapNotas();

            MostrarVacio();
        }

        /// <summary>Reajusta el ancho máximo de las notas (labels con span de 2 columnas) al ancho actual.</summary>
        private void AjustarWrapNotas()
        {
            int ancho = Math.Max(120, _tabla.ClientSize.Width - 24);
            foreach (Control c in _tabla.Controls)
                if (c is Label lbl && _tabla.GetColumnSpan(lbl) == 2 && lbl.AutoSize)
                    lbl.MaximumSize = new System.Drawing.Size(ancho, 0);
        }

        /// <summary>Actualiza las referencias vivas (al abrir/crear un proyecto).</summary>
        public void UsarRed(RedGeometrica red, List<Transformador> transformadores)
        {
            _red = red;
            _transformadores = transformadores;
        }

        private void Fila(string etiqueta, Control control)
        {
            _tabla.Controls.Add(new Label { Text = etiqueta, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 5, 8, 0) });
            _tabla.Controls.Add(control);
        }

        /// <summary>Añade una nota/encabezado que ocupa las dos columnas y hace wrap (evita scroll horizontal).</summary>
        private void Nota(string texto, bool negrita = false, System.Drawing.Color? color = null)
        {
            var lbl = new Label
            {
                Text = texto,
                AutoSize = true,
                MaximumSize = new System.Drawing.Size(Math.Max(120, _tabla.ClientSize.Width - 24), 0),
                Font = negrita ? new Font(Font, FontStyle.Bold) : Font,
                ForeColor = color ?? ForeColor,
                Padding = new Padding(0, negrita ? 8 : 2, 0, 3)
            };
            _tabla.Controls.Add(lbl);
            _tabla.SetColumnSpan(lbl, 2);
        }

        public void MostrarNodo(Nodo? nodo)
        {
            _tramo = null;
            _nodo = nodo;
            if (nodo == null) { MostrarVacio(); return; }

            _cargando = true;
            _titulo.Text = $"Poste / nodo: {nodo.Id}";
            _tabla.Controls.Clear();
            _tabla.RowStyles.Clear();
            _txtId.Text = nodo.Id;
            _numX.Value = (decimal)Math.Clamp(nodo.X, -1_000_000, 1_000_000);
            _numY.Value = (decimal)Math.Clamp(nodo.Y, -1_000_000, 1_000_000);
            _cmbTipoNodo.SelectedItem = nodo.Tipo;
            _numAltura.Value = (decimal)Math.Clamp(nodo.AlturaPosteM, 5, 40);
            _txtTrafo.Text = nodo.TransformadorId ?? "";

            Fila("ID:", _txtId);
            Fila("X (m):", _numX);
            Fila("Y (m):", _numY);

            // Distancia de traza acumulada desde el primer poste (alimentación) hasta este poste
            double? distTraza = ProveedorDistancia?.Invoke(nodo.Id);
            string textoDist = distTraza.HasValue
                ? $"{distTraza.Value:0.0} m  ({distTraza.Value / 1000:0.###} km)"
                : "no alcanzable desde alimentación";
            Fila("Dist. al 1er poste:", new Label { Text = textoDist, AutoSize = true, Font = new Font(Font, FontStyle.Bold), ForeColor = System.Drawing.Color.FromArgb(40, 90, 200), Padding = new Padding(0, 5, 0, 0) });

            Fila("Tipo estructura:", _cmbTipoNodo);
            Fila("Altura poste (m):", _numAltura);
            Fila("Transformador (id):", _txtTrafo);
            Nota("Vacío = sin transformador", color: System.Drawing.Color.Gray);

            // Datos de subestación: solo si el nodo tiene un transformador asociado
            _trafoActual = null;
            if (!string.IsNullOrWhiteSpace(nodo.TransformadorId))
            {
                _trafoActual = _transformadores.FirstOrDefault(t => t.Id == nodo.TransformadorId);
                if (_trafoActual != null)
                {
                    _txtZet.Text = _trafoActual.Zet;
                    _cmbSubestacion.SelectedItem = _trafoActual.TipoSubestacion;
                    Nota("── Subestación ──", negrita: true);
                    Fila("ZET:", _txtZet);
                    Fila("Tipo subestación:", _cmbSubestacion);
                    Fila("Potencia (kVA):", new Label { Text = _trafoActual.PotenciaNormalizadaKva().ToString("0.#"), AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
                }
            }
            _cargando = false;
        }

        public void MostrarTramo(Tramo? tramo)
        {
            _nodo = null;
            _tramo = tramo;
            if (tramo == null) { MostrarVacio(); return; }

            _cargando = true;
            _titulo.Text = $"Tramo: {tramo.DesdeNodoId} → {tramo.HastaNodoId}";
            _tabla.Controls.Clear();
            _cmbTipoTramo.SelectedItem = tramo.Tipo;
            _cmbTipoLinea.SelectedItem = tramo.TipoLinea;
            _cmbDisposicion.SelectedItem = tramo.Disposicion;
            _cmbEstilo.SelectedItem = tramo.Estilo;
            _txtColor.Text = tramo.ColorHex;
            _numCurva1.Value = (decimal)Math.Clamp(tramo.Ctrl1NormalM, -100000, 100000);
            _numCurva2.Value = (decimal)Math.Clamp(tramo.Ctrl2NormalM, -100000, 100000);
            _chkRamal.Checked = _red.BuscarNodo(tramo.DesdeNodoId)?.Tipo == TipoNodo.Derivacion;
            _lblLongitud.Text = $"Longitud real: {_red.LongitudTramoM(tramo):0.0} m";
            _lblConductores.Text = $"N° de conductores: {tramo.NumeroConductores}";

            Nota("── Geometría ──", negrita: true);
            Fila("Tipo de tramo:", _cmbTipoTramo);
            bool esBezier = tramo.Tipo == TipoTramo.Bezier;
            if (esBezier)
            {
                Fila("Curvatura 1 (m):", _numCurva1);
                Fila("Curvatura 2 (m):", _numCurva2);
                Nota("Arrastrá las manijas naranjas en el canvas para moldear la curva.", color: System.Drawing.Color.Gray);
            }
            _tabla.Controls.Add(_chkRamal);
            _tabla.SetColumnSpan(_chkRamal, 2);
            _tabla.Controls.Add(_lblLongitud);
            _tabla.SetColumnSpan(_lblLongitud, 2);

            Nota("── Línea eléctrica ──", negrita: true);
            Fila("Tipo de línea:", _cmbTipoLinea);
            Fila("Disposición:", _cmbDisposicion);
            _tabla.Controls.Add(_lblConductores);
            _tabla.SetColumnSpan(_lblConductores, 2);

            Nota("── Representación ──", negrita: true);
            Fila("Estilo de trazo:", _cmbEstilo);
            var panelColor = new Panel { Dock = DockStyle.Fill, Height = 24 };
            panelColor.Controls.Add(_txtColor);
            panelColor.Controls.Add(_btnColor);
            Fila("Color (#RRGGBB):", panelColor);
            Nota("Color vacío = color por tipo de línea.", color: System.Drawing.Color.Gray);
            _cargando = false;
        }

        private void ElegirColor()
        {
            using var dlg = new ColorDialog();
            if (!string.IsNullOrWhiteSpace(_txtColor.Text))
            {
                try { dlg.Color = System.Drawing.ColorTranslator.FromHtml(_txtColor.Text); } catch { }
            }
            if (dlg.ShowDialog() == DialogResult.OK)
                _txtColor.Text = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
        }

        private void MostrarVacio()
        {
            _titulo.Text = "Propiedades";
            _tabla.Controls.Clear();
            Nota("Seleccione un poste o un tramo con la herramienta Seleccionar.", color: System.Drawing.Color.Gray);
        }

        private void AplicarNodo()
        {
            if (_cargando || _nodo == null) return;
            _nodo.X = (double)_numX.Value;
            _nodo.Y = (double)_numY.Value;
            _nodo.Tipo = (TipoNodo)_cmbTipoNodo.SelectedItem!;
            _nodo.AlturaPosteM = (double)_numAltura.Value;
            string? nuevoTrafo = string.IsNullOrWhiteSpace(_txtTrafo.Text) ? null : _txtTrafo.Text.Trim();
            bool cambioTrafo = nuevoTrafo != _nodo.TransformadorId;
            _nodo.TransformadorId = nuevoTrafo;
            Cambiado?.Invoke();
            // Si cambió el id del trafo, recargar la ficha para mostrar/ocultar los datos de subestación
            if (cambioTrafo) MostrarNodo(_nodo);
        }

        private void AplicarTrafo()
        {
            if (_cargando || _trafoActual == null) return;
            _trafoActual.Zet = _txtZet.Text.Trim();
            _trafoActual.TipoSubestacion = (TipoSubestacion)_cmbSubestacion.SelectedItem!;
            Cambiado?.Invoke();
        }

        private void AplicarTramo()
        {
            if (_cargando || _tramo == null) return;
            var tipoAnterior = _tramo.Tipo;
            _tramo.Tipo = (TipoTramo)_cmbTipoTramo.SelectedItem!;
            _tramo.TipoLinea = (TipoLinea)_cmbTipoLinea.SelectedItem!;
            _tramo.Disposicion = (DisposicionConductores)_cmbDisposicion.SelectedItem!;
            _tramo.Estilo = (EstiloTrazo)_cmbEstilo.SelectedItem!;
            _tramo.ColorHex = _txtColor.Text.Trim();
            _tramo.Ctrl1NormalM = (double)_numCurva1.Value;
            _tramo.Ctrl2NormalM = (double)_numCurva2.Value;
            // "Es ramal": marca/desmarca el nodo origen como derivación
            var origen = _red.BuscarNodo(_tramo.DesdeNodoId);
            if (origen != null)
            {
                if (_chkRamal.Checked && origen.Tipo != TipoNodo.Alimentacion) origen.Tipo = TipoNodo.Derivacion;
                else if (!_chkRamal.Checked && origen.Tipo == TipoNodo.Derivacion) origen.Tipo = TipoNodo.Suspension;
            }
            _lblLongitud.Text = $"Longitud real: {_red.LongitudTramoM(_tramo):0.0} m";
            _lblConductores.Text = $"N° de conductores: {_tramo.NumeroConductores}";
            Cambiado?.Invoke();
            // Si cambió el tipo de tramo (p. ej. a/desde Bézier), recargar la ficha para mostrar/ocultar la curvatura
            if (tipoAnterior != _tramo.Tipo) MostrarTramo(_tramo);
        }
    }
}
