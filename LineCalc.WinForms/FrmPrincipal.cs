using LineCalc.Core.Calculators;
using LineCalc.Core.Export;
using LineCalc.Core.Models;

namespace LineCalc.WinForms
{
    public class FrmPrincipal : Form
    {
        // Estado del proyecto
        private Proyecto _proyecto = new();
        private string? _rutaArchivo;

        // Resultados actuales (para exportación)
        private ResultadoLinea? _ultimoResultado;
        private List<Transformador> _ultimosTrafos = new();

        // --- Controles: cabecera / proyecto ---
        private readonly TextBox _txtNombre = new() { Width = 260 };
        private readonly TextBox _txtCliente = new() { Width = 260 };
        private readonly TextBox _txtObra = new() { Width = 260 };
        private readonly TextBox _txtLocalidad = new() { Width = 260 };
        private readonly TextBox _txtProyectista = new() { Width = 260 };
        private readonly TextBox _txtMatricula = new() { Width = 260 };
        private readonly DateTimePicker _dtpFecha = new() { Width = 160, Format = DateTimePickerFormat.Short };
        private readonly TextBox _txtObs = new() { Width = 500, Height = 80, Multiline = true, ScrollBars = ScrollBars.Vertical };

        // --- Controles: parámetros de línea ---
        private readonly NumericUpDown _numTension = new() { DecimalPlaces = 0, Minimum = 220, Maximum = 500000, Value = 13200, Width = 110 };
        private readonly NumericUpDown _numPccRed = new() { DecimalPlaces = 0, Minimum = 1, Maximum = 5000, Value = 100, Width = 90 };
        private readonly NumericUpDown _numCostoKwh = new() { DecimalPlaces = 3, Minimum = 0, Maximum = 100, Value = 0.12M, Increment = 0.01M, Width = 90 };
        private readonly ComboBox _cmbConductor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        private readonly ComboBox _cmbZona = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        private readonly NumericUpDown _numVanoRegla = new() { DecimalPlaces = 0, Minimum = 20, Maximum = 1000, Value = 70, Width = 90 };
        private readonly NumericUpDown _numTendido = new() { DecimalPlaces = 1, Minimum = 1, Maximum = 30, Value = 8, Width = 90 };

        // --- Grids de resultados ---
        private readonly DataGridView _gridTrafos = new() { Dock = DockStyle.Fill, AllowUserToAddRows = true };
        private readonly DataGridView _gridCaida = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly DataGridView _gridCc = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly DataGridView _gridProt = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly DataGridView _gridMecanico = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly DataGridView _gridSeccion = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        private readonly DataGridView _gridConductores = new() { Dock = DockStyle.Fill, AllowUserToAddRows = true, AutoGenerateColumns = false };

        // --- CRUD del catálogo de materiales ---
        private readonly DataGridView _gridCatMateriales = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
        private readonly TextBox _txtBuscarMat = new() { Width = 180 };
        private readonly ComboBox _cmbFiltroRubro = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        private readonly Label _lblContadorMat = new() { AutoSize = true, Padding = new Padding(10, 8, 0, 0), ForeColor = System.Drawing.Color.DimGray };

        private readonly Label _lblResumen = new() { Dock = DockStyle.Bottom, Height = 50, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0) };
        private readonly Label _lblPerdidas = new() { Dock = DockStyle.Bottom, Height = 40, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0) };

        // --- Materiales / presupuesto ---
        private readonly DataGridView _gridComputo = new() { Dock = DockStyle.Fill, AllowUserToAddRows = true, AutoGenerateColumns = false };
        private readonly TextBox _txtMoneda = new() { Width = 50, Text = "$" };
        private readonly NumericUpDown _numGG = new() { DecimalPlaces = 1, Minimum = 0, Maximum = 100, Value = 15, Width = 70 };
        private readonly NumericUpDown _numBeneficio = new() { DecimalPlaces = 1, Minimum = 0, Maximum = 100, Value = 10, Width = 70 };
        private readonly NumericUpDown _numIva = new() { DecimalPlaces = 1, Minimum = 0, Maximum = 100, Value = 21, Width = 70 };
        private readonly Label _lblTotales = new() { Dock = DockStyle.Bottom, Height = 90, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), Font = new Font("Segoe UI", 9, FontStyle.Regular) };

        // --- Canvas CAD ---
        private readonly CanvasCad _canvas = new() { Dock = DockStyle.Fill };
        private readonly Label _lblCanvasEstado = new() { Dock = DockStyle.Bottom, Height = 24, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0) };
        private PanelPropiedades? _panelProps;
        private ResultadoRed? _ultimoResultadoRed;

        public FrmPrincipal()
        {
            Text = "LineCalc - Cálculo de Líneas MT/BT";
            Width = 1000;
            Height = 720;
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;

            _cmbZona.DataSource = Enum.GetValues(typeof(ZonaAEA));

            Controls.Add(ConstruirTabs());
            Controls.Add(_lblResumen);
            Controls.Add(ConstruirMenu());

            CargarProyectoEnUI(NuevoProyectoEjemplo());
        }

        // ============================ MENÚ ============================
        private MenuStrip ConstruirMenu()
        {
            var menu = new MenuStrip();
            var mArchivo = new ToolStripMenuItem("Archivo");
            mArchivo.DropDownItems.Add("Nuevo", null, (_, _) => { GuardarUIaProyecto(); CargarProyectoEnUI(new Proyecto()); _rutaArchivo = null; });
            mArchivo.DropDownItems.Add("Abrir...", null, (_, _) => AbrirProyecto());
            mArchivo.DropDownItems.Add("Guardar", null, (_, _) => GuardarProyecto(false));
            mArchivo.DropDownItems.Add("Guardar como...", null, (_, _) => GuardarProyecto(true));
            mArchivo.DropDownItems.Add(new ToolStripSeparator());
            mArchivo.DropDownItems.Add("Exportar Excel...", null, (_, _) => ExportarExcel());
            mArchivo.DropDownItems.Add("Exportar PDF...", null, (_, _) => ExportarPdf());
            mArchivo.DropDownItems.Add(new ToolStripSeparator());
            mArchivo.DropDownItems.Add("Salir", null, (_, _) => Close());
            menu.Items.Add(mArchivo);

            var mCalcular = new ToolStripMenuItem("Calcular todo", null, (_, _) => CalcularTodo());
            menu.Items.Add(mCalcular);
            return menu;
        }

        // ============================ TABS ============================
        private TabControl ConstruirTabs()
        {
            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(TabProyecto());
            tabs.TabPages.Add(TabTraza());
            tabs.TabPages.Add(TabTransformadores());
            tabs.TabPages.Add(TabCaida());
            tabs.TabPages.Add(TabCortocircuito());
            tabs.TabPages.Add(TabMecanico());
            tabs.TabPages.Add(TabSeccion());
            tabs.TabPages.Add(TabMateriales());
            tabs.TabPages.Add(TabCatalogoMateriales());
            tabs.TabPages.Add(TabConductores());
            return tabs;
        }

        private TabPage TabProyecto()
        {
            var page = new TabPage("Proyecto");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(15), AutoScroll = true };
            void Fila(string etiqueta, Control control)
            {
                layout.Controls.Add(new Label { Text = etiqueta, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 10, 0) });
                layout.Controls.Add(control);
            }
            Fila("Nombre del proyecto:", _txtNombre);
            Fila("Cliente:", _txtCliente);
            Fila("Obra:", _txtObra);
            Fila("Localidad:", _txtLocalidad);
            Fila("Proyectista:", _txtProyectista);
            Fila("Matrícula:", _txtMatricula);
            Fila("Fecha:", _dtpFecha);
            Fila("Observaciones:", _txtObs);

            var sep = new Label { Text = "── Parámetros de la línea ──", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Padding = new Padding(0, 15, 0, 5) };
            layout.Controls.Add(sep); layout.Controls.Add(new Label());
            Fila("Tensión de línea (V):", _numTension);
            Fila("Pot. cortocircuito red (MVA):", _numPccRed);
            Fila("Costo energía ($/kWh):", _numCostoKwh);
            Fila("Conductor:", _cmbConductor);
            Fila("Zona climática (AEA):", _cmbZona);
            Fila("Vano regla (m):", _numVanoRegla);
            Fila("Tensión de tendido (kg/mm²):", _numTendido);
            page.Controls.Add(layout);
            return page;
        }

        private TabPage TabTraza()
        {
            var page = new TabPage("Traza (CAD)");

            var barra = new ToolStrip { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden };
            ToolStripButton Btn(string texto, HerramientaCad h, string tip)
            {
                var b = new ToolStripButton(texto) { CheckOnClick = true, ToolTipText = tip, DisplayStyle = ToolStripItemDisplayStyle.Text };
                b.Click += (_, _) =>
                {
                    foreach (var it in barra.Items.OfType<ToolStripButton>()) it.Checked = it == b;
                    _canvas.Herramienta = h;
                };
                barra.Items.Add(b);
                return b;
            }
            var bSel = Btn("Seleccionar", HerramientaCad.Seleccionar, "Seleccionar y mover nodos (arrastrar)");
            bSel.Checked = true;
            barra.Items.Add(new ToolStripSeparator());
            Btn("Poste", HerramientaCad.Poste, "Colocar poste (clic en el canvas)");
            Btn("Transformador", HerramientaCad.Transformador, "Colocar transformador / asignar a un poste");
            Btn("Poste c/ trafo", HerramientaCad.PosteConTrafo, "Colocar un poste con transformador en un solo paso");
            barra.Items.Add(new ToolStripSeparator());
            Btn("Línea", HerramientaCad.Linea, "Trazar línea (clic origen, clic destino; continúa encadenando). El tipo (Recta/Quiebre/Bézier) y el ramal se ajustan en Propiedades del tramo.");
            barra.Items.Add(new ToolStripSeparator());

            var btnBorrar = new ToolStripButton("Borrar selección") { ToolTipText = "Borrar los elementos seleccionados (Supr)" };
            btnBorrar.Click += (_, _) => BorrarSeleccionCanvas();
            barra.Items.Add(btnBorrar);
            barra.Items.Add(new ToolStripSeparator());

            var btnEncuadrar = new ToolStripButton("Encuadrar") { ToolTipText = "Ajustar toda la traza a la vista" };
            btnEncuadrar.Click += (_, _) => _canvas.EncuadrarTodo();
            barra.Items.Add(btnEncuadrar);

            var btnCaida = new ToolStripButton("Ver ΔV") { CheckOnClick = true, ToolTipText = "Colorear los nodos según su caída de tensión" };
            btnCaida.Click += (_, _) => { _canvas.MostrarCaida = btnCaida.Checked; if (btnCaida.Checked) CalcularRedYColorear(); _canvas.Refrescar(); };
            barra.Items.Add(btnCaida);

            var btnSnap = new ToolStripButton("Snap grilla") { CheckOnClick = true, Checked = true, ToolTipText = "Ajustar postes a la grilla del vano (Shift al arrastrar = libre)" };
            btnSnap.Click += (_, _) => _canvas.AjustarAGrilla = btnSnap.Checked;
            barra.Items.Add(btnSnap);

            var btnSnapQ = new ToolStripButton("Snap quiebre") { CheckOnClick = true, Checked = true, ToolTipText = "Ajustar el vértice del quiebre 90° a la grilla del vano" };
            btnSnapQ.Click += (_, _) => { _canvas.SnapQuiebre = btnSnapQ.Checked; _canvas.Refrescar(); };
            barra.Items.Add(btnSnapQ);
            barra.Items.Add(new ToolStripSeparator());

            var btnSync = new ToolStripButton("Aplicar a cálculos ▶") { ToolTipText = "Sincronizar la traza con los datos y recalcular todo" };
            btnSync.Click += (_, _) => { SincronizarDesdeCanvas(); CalcularTodo(); CalcularRedYColorear(); MessageBox.Show("Traza aplicada: distancias y longitudes actualizadas.", "LineCalc"); };
            barra.Items.Add(btnSync);

            _canvas.VanoGrillaM = (double)_numVanoRegla.Value;
            _numVanoRegla.ValueChanged += (_, _) => { _canvas.VanoGrillaM = (double)_numVanoRegla.Value; _canvas.Refrescar(); };
            _canvas.RedModificada += () => SincronizarDesdeCanvas();
            _canvas.Estado += s => _lblCanvasEstado.Text = s;

            // Panel de propiedades del nodo/tramo seleccionado
            _panelProps = new PanelPropiedades(_canvas.Red, _proyecto.Transformadores) { Dock = DockStyle.Fill };
            _panelProps.ProveedorDistancia = id => _canvas.DistanciaTrazaDe(id);
            _panelProps.Cambiado += () => { _canvas.Refrescar(); SincronizarDesdeCanvas(); };
            _canvas.NodoSeleccionado += n => _panelProps!.MostrarNodo(n);
            _canvas.TramoSeleccionado += t => _panelProps!.MostrarTramo(t);

            var ayuda = new Label { Dock = DockStyle.Top, Height = 22, Padding = new Padding(8, 3, 0, 0), ForeColor = System.Drawing.Color.DimGray,
                Text = "Rueda = zoom · centro/Espacio+arrastrar = desplazar · Ctrl+clic = selección múltiple · arrastrar etiqueta = reubicarla · Ctrl+A = todo · Supr = borrar · Shift+arrastrar = libre" };

            // El panel de propiedades vive dentro de un contenedor acoplable/flotante/pineable
            const int anchoDock = 270;
            var acoplable = new PanelAcoplable(_panelProps, "Propiedades");
            var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
            split.Panel1.Controls.Add(_canvas);
            split.Panel2.Controls.Add(acoplable);
            acoplable.Dock = DockStyle.Fill;
            acoplable.ConfigurarHost(split.Panel2, split, anchoDock);
            // Al mover el mouse fuera del panel despineado, se vuelve a colapsar
            split.Panel1.MouseEnter += (_, _) => acoplable.ColapsarSiCorresponde();
            _canvas.MouseEnter += (_, _) => acoplable.ColapsarSiCorresponde();

            page.Controls.Add(split);
            page.Controls.Add(ayuda);
            page.Controls.Add(barra);
            page.Controls.Add(_lblCanvasEstado);
            page.HandleCreated += (_, _) => { try { split.SplitterDistance = split.Width - anchoDock; } catch { } };
            return page;
        }

        private void BorrarSeleccionCanvas()
        {
            int n = _canvas.CantidadSeleccion;
            if (n == 0) { MessageBox.Show("No hay elementos seleccionados. Selecciónelos con la herramienta Seleccionar (Ctrl+clic o rectángulo).", "LineCalc"); return; }
            if (n > 1 && MessageBox.Show($"¿Borrar {n} elementos seleccionados?", "LineCalc", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            _canvas.BorrarSeleccion();
        }

        /// <summary>Calcula la caída de tensión sobre la red geométrica y colorea el canvas.</summary>
        private void CalcularRedYColorear()
        {
            var red = _canvas.Red;
            if (red.Tramos.Count == 0) { _canvas.CaidaPorNodo = new(); return; }
            SincronizarDesdeCanvas();
            var calc = new RedCalculator(red, _proyecto.ConductorActivo(), _proyecto.TensionLineaV);
            _ultimoResultadoRed = calc.Calcular(_proyecto.Transformadores);
            // ΔV acumulada por nodo (destino de cada tramo) + raíz en 0
            var mapa = new Dictionary<string, double>();
            var raiz = red.Raiz();
            if (raiz != null) mapa[raiz.Id] = 0;
            foreach (var t in _ultimoResultadoRed.Tramos)
                mapa[t.HastaNodoId] = t.CaidaAcumuladaPorc;
            _canvas.CaidaPorNodo = mapa;
        }

        /// <summary>
        /// Sincroniza los transformadores ubicados en el canvas con la grilla de transformadores:
        /// crea los que falten y actualiza la DistanciaKm de todos según su posición en la traza.
        /// </summary>
        private void SincronizarDesdeCanvas()
        {
            var red = _canvas.Red;
            if (red.Nodos.Count == 0) return;

            // Asegurar que cada trafo del canvas exista en la lista de transformadores del proyecto
            foreach (var nodo in red.Nodos.Where(n => n.TransformadorId != null))
            {
                if (!_proyecto.Transformadores.Any(t => t.Id == nodo.TransformadorId))
                    _proyecto.Transformadores.Add(new Transformador { Id = nodo.TransformadorId!, DistanciaKm = 0 });
            }
            // Derivar distancias desde la geometría
            if (red.Tramos.Count > 0)
                new RedCalculator(red, _proyecto.ConductorActivo(), _proyecto.TensionLineaV)
                    .SincronizarDistancias(_proyecto.Transformadores);

            RefrescarGridTrafosDesdeProyecto();
        }

        private void RefrescarGridTrafosDesdeProyecto()
        {
            _gridTrafos.Rows.Clear();
            foreach (var t in _proyecto.Transformadores)
            {
                int nDom = t.Usuarios.Count(u => u.Tipo == TipoUsuario.Domiciliario);
                int nInd = t.Usuarios.Count(u => u.Tipo == TipoUsuario.IndustrialPequeno);
                double kwDom = t.Usuarios.FirstOrDefault(u => u.Tipo == TipoUsuario.Domiciliario)?.PotenciaConectadaKw ?? 0;
                double kwInd = t.Usuarios.FirstOrDefault(u => u.Tipo == TipoUsuario.IndustrialPequeno)?.PotenciaConectadaKw ?? 0;
                _gridTrafos.Rows.Add(t.Id, t.DistanciaKm.ToString("0.###"), nDom.ToString(), kwDom.ToString(), nInd.ToString(), kwInd.ToString());
            }
        }

        private TabPage TabTransformadores()
        {
            var page = new TabPage("Transformadores");
            ConfigurarGridTrafos();
            var panel = new Panel { Dock = DockStyle.Top, Height = 40 };
            var btnCalc = new Button { Text = "Calcular todo", Width = 120, Left = 10, Top = 6 };
            btnCalc.Click += (_, _) => CalcularTodo();
            panel.Controls.Add(btnCalc);
            page.Controls.Add(_gridTrafos);
            page.Controls.Add(panel);
            return page;
        }

        private TabPage TabCaida()
        {
            var page = new TabPage("Caída de tensión");
            page.Controls.Add(_gridCaida);
            page.Controls.Add(_lblResumen2);
            return page;
        }
        private readonly Label _lblResumen2 = new() { Dock = DockStyle.Bottom, Height = 40, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0) };

        private TabPage TabCortocircuito()
        {
            var page = new TabPage("Cortocircuito y protecciones");
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel1.Controls.Add(_gridCc);
            split.Panel1.Controls.Add(new Label { Text = "Perfil de cortocircuito", Dock = DockStyle.Top, Height = 22, Font = new Font(Font, FontStyle.Bold) });
            split.Panel2.Controls.Add(_gridProt);
            split.Panel2.Controls.Add(new Label { Text = "Selección de fusibles por transformador", Dock = DockStyle.Top, Height = 22, Font = new Font(Font, FontStyle.Bold) });
            page.Controls.Add(split);
            return page;
        }

        private TabPage TabMecanico()
        {
            var page = new TabPage("Cálculo mecánico");
            page.Controls.Add(_gridMecanico);
            page.Controls.Add(new Label { Text = "Ecuación de cambio de estado (tabla de tendido)", Dock = DockStyle.Top, Height = 22, Font = new Font(Font, FontStyle.Bold) });
            return page;
        }

        private TabPage TabSeccion()
        {
            var page = new TabPage("Sección económica");
            page.Controls.Add(_gridSeccion);
            page.Controls.Add(_lblPerdidas);
            page.Controls.Add(new Label { Text = "Comparativa de conductores (caída, ampacidad y pérdidas)", Dock = DockStyle.Top, Height = 22, Font = new Font(Font, FontStyle.Bold) });
            return page;
        }

        private TabPage TabMateriales()
        {
            var page = new TabPage("Materiales y presupuesto");
            ConfigurarGridComputo();

            var panel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 8, 0, 0) };
            var btnAuto = new Button { Text = "Generar cómputo automático", Width = 200 };
            btnAuto.Click += (_, _) => GenerarComputoAuto();
            panel.Controls.Add(btnAuto);
            var btnRecalc = new Button { Text = "Recalcular totales", Width = 140, Margin = new Padding(10, 0, 0, 0) };
            btnRecalc.Click += (_, _) => RecalcularTotales();
            panel.Controls.Add(btnRecalc);

            var btnApu = new Button { Text = "Editar APU del ítem…", Width = 150, Margin = new Padding(10, 0, 0, 0) };
            btnApu.Click += (_, _) => EditarApuSeleccionado();
            panel.Controls.Add(btnApu);

            var btnImp = new Button { Text = "Importar catálogo…", Width = 150, Margin = new Padding(10, 0, 0, 0) };
            btnImp.Click += (_, _) => ImportarCatalogoMateriales();
            panel.Controls.Add(btnImp);

            var btnExp = new Button { Text = "Exportar catálogo…", Width = 150, Margin = new Padding(10, 0, 0, 0) };
            btnExp.Click += (_, _) => ExportarCatalogoMateriales();
            panel.Controls.Add(btnExp);
            void Campo(string etiqueta, Control c)
            {
                panel.Controls.Add(new Label { Text = etiqueta, AutoSize = true, Margin = new Padding(15, 6, 3, 0) });
                panel.Controls.Add(c);
            }
            Campo("Moneda:", _txtMoneda);
            Campo("GG %:", _numGG);
            Campo("Benef. %:", _numBeneficio);
            Campo("IVA %:", _numIva);
            foreach (var n in new[] { _numGG, _numBeneficio, _numIva }) n.ValueChanged += (_, _) => RecalcularTotales();
            _gridComputo.CellEndEdit += (_, _) => RecalcularTotales();
            _gridComputo.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditarApuSeleccionado(); };

            page.Controls.Add(_gridComputo);
            page.Controls.Add(_lblTotales);
            page.Controls.Add(panel);
            return page;
        }

        private void ConfigurarGridComputo()
        {
            _gridComputo.Columns.Clear();
            _gridComputo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Código", Name = "Codigo", Width = 80 });
            _gridComputo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Descripción", Name = "Descripcion", Width = 300 });
            var colRubro = new DataGridViewComboBoxColumn { HeaderText = "Rubro", Name = "Rubro", Width = 120 };
            colRubro.DataSource = Enum.GetValues(typeof(RubroMaterial));
            _gridComputo.Columns.Add(colRubro);
            _gridComputo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Unidad", Name = "Unidad", Width = 60 });
            _gridComputo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad", Name = "Cantidad", Width = 80 });
            _gridComputo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "P. Unitario", Name = "Precio", Width = 90 });
            _gridComputo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Subtotal", Name = "Subtotal", Width = 100, ReadOnly = true });
        }

        private void GenerarComputoAuto()
        {
            try
            {
                var resultados = ArmarResultados();
                var items = new ComputoCalculator(_proyecto.CatalogoMateriales)
                    .Generar(resultados, vanoReglaM: (double)_numVanoRegla.Value);
                _proyecto.Presupuesto.Items = items;
                CargarComputoEnGrid();
                RecalcularTotales();
                MessageBox.Show($"Cómputo generado: {items.Count} ítems. Ajuste cantidades y precios según su lista.", "LineCalc");
            }
            catch (Exception ex) { MessageBox.Show($"No se pudo generar el cómputo: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void CargarComputoEnGrid()
        {
            _gridComputo.Rows.Clear();
            foreach (var it in _proyecto.Presupuesto.Items)
                _gridComputo.Rows.Add(it.Codigo, it.Descripcion, it.Rubro, it.Unidad,
                    it.Cantidad.ToString(), it.PrecioUnitario.ToString(), it.Subtotal.ToString("N2"));
        }

        private List<ItemComputo> LeerComputoDeGrid()
        {
            var lista = new List<ItemComputo>();
            foreach (DataGridViewRow row in _gridComputo.Rows)
            {
                if (row.IsNewRow || row.Cells["Codigo"].Value == null) continue;
                Enum.TryParse<RubroMaterial>(row.Cells["Rubro"].Value?.ToString(), out var rubro);
                lista.Add(new ItemComputo
                {
                    Codigo = row.Cells["Codigo"].Value?.ToString() ?? "",
                    Descripcion = row.Cells["Descripcion"].Value?.ToString() ?? "",
                    Rubro = rubro,
                    Unidad = row.Cells["Unidad"].Value?.ToString() ?? "u",
                    Cantidad = ParseD(row.Cells["Cantidad"].Value),
                    PrecioUnitario = ParseD(row.Cells["Precio"].Value),
                    Origen = "manual"
                });
            }
            return lista;
        }

        private void RecalcularTotales()
        {
            var pre = _proyecto.Presupuesto;
            pre.Items = LeerComputoDeGrid();
            pre.Moneda = string.IsNullOrWhiteSpace(_txtMoneda.Text) ? "$" : _txtMoneda.Text;
            pre.GastosGeneralesPorc = (double)_numGG.Value;
            pre.BeneficioPorc = (double)_numBeneficio.Value;
            pre.IvaPorc = (double)_numIva.Value;

            // Refrescar columna Subtotal
            foreach (DataGridViewRow row in _gridComputo.Rows)
            {
                if (row.IsNewRow || row.Cells["Codigo"].Value == null) continue;
                double sub = ParseD(row.Cells["Cantidad"].Value) * ParseD(row.Cells["Precio"].Value);
                row.Cells["Subtotal"].Value = sub.ToString("N2");
            }

            string m = pre.Moneda;
            _lblTotales.Text =
                $"Materiales: {m}{pre.CostoMateriales:N2}    Mano de obra: {m}{pre.CostoManoObra:N2}    Costo directo: {m}{pre.CostoDirecto:N2}\n" +
                $"Gastos generales ({pre.GastosGeneralesPorc:0.#}%): {m}{pre.GastosGenerales:N2}    Beneficio ({pre.BeneficioPorc:0.#}%): {m}{pre.Beneficio:N2}\n" +
                $"Subtotal neto: {m}{pre.SubtotalNeto:N2}    IVA ({pre.IvaPorc:0.#}%): {m}{pre.Iva:N2}\n" +
                $"TOTAL: {m}{pre.Total:N2}";
        }

        // ---------------- APU por ítem ----------------
        private void EditarApuSeleccionado()
        {
            if (_gridComputo.CurrentRow == null || _gridComputo.CurrentRow.IsNewRow) { MessageBox.Show("Seleccione un ítem del cómputo."); return; }
            var row = _gridComputo.CurrentRow;
            string codigo = row.Cells["Codigo"].Value?.ToString() ?? "";
            string descripcion = row.Cells["Descripcion"].Value?.ToString() ?? "";

            // Recuperar el APU actual del ítem (desde el presupuesto en memoria)
            RecalcularTotales();
            var item = _proyecto.Presupuesto.Items.FirstOrDefault(i => i.Codigo == codigo);
            var apu = item?.Apu ?? new List<ComponenteApu>();

            using var dlg = new FrmApu(codigo, descripcion, apu, _txtMoneda.Text);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            // Aplicar: guardar APU en el material del catálogo y en el ítem, y actualizar el precio
            var material = _proyecto.CatalogoMateriales.FirstOrDefault(mm => mm.Codigo == codigo);
            if (material != null) { material.Apu = dlg.Componentes; material.ActualizarPrecioDesdeApu(); }
            if (item != null) { item.Apu = dlg.Componentes; item.PrecioUnitario = dlg.PrecioCalculado; }
            row.Cells["Precio"].Value = dlg.PrecioCalculado.ToString();
            RecalcularTotales();
        }

        // ---------------- Import / export de catálogo ----------------
        private void ImportarCatalogoMateriales()
        {
            using var ofd = new OpenFileDialog { Filter = "Catálogo (JSON o CSV)|*.json;*.csv|JSON|*.json|CSV|*.csv", Title = "Importar catálogo de materiales" };
            if (ofd.ShowDialog() != DialogResult.OK) return;
            try
            {
                var importado = ofd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
                    ? CatalogoMaterialesIO.ImportarCsv(ofd.FileName)
                    : CatalogoMaterialesIO.ImportarJson(ofd.FileName);
                var (upd, add) = CatalogoMaterialesIO.Fusionar(_proyecto.CatalogoMateriales, importado);
                RefrescarCatMateriales();
                MessageBox.Show($"Catálogo importado: {add} nuevos, {upd} actualizados.", "LineCalc");
            }
            catch (Exception ex) { MessageBox.Show($"No se pudo importar: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ExportarCatalogoMateriales()
        {
            using var sfd = new SaveFileDialog { Filter = "JSON (con APU)|*.json|CSV (plano)|*.csv", FileName = "catalogo_materiales.json" };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try
            {
                if (sfd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                    CatalogoMaterialesIO.ExportarCsv(sfd.FileName, _proyecto.CatalogoMateriales);
                else
                    CatalogoMaterialesIO.ExportarJson(sfd.FileName, _proyecto.CatalogoMateriales);
                MessageBox.Show("Catálogo exportado.", "LineCalc");
            }
            catch (Exception ex) { MessageBox.Show($"No se pudo exportar: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        // ============================ CRUD CATÁLOGO DE MATERIALES ============================
        private TabPage TabCatalogoMateriales()
        {
            var page = new TabPage("Catálogo materiales");
            ConfigurarGridCatMateriales();

            var barra = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(8, 7, 0, 0) };
            Button Btn(string txt, int w, Action onClick)
            {
                var b = new Button { Text = txt, Width = w, Margin = new Padding(0, 0, 6, 0) };
                b.Click += (_, _) => onClick();
                barra.Controls.Add(b);
                return b;
            }
            Btn("Nuevo", 80, NuevoMaterial);
            Btn("Editar", 80, EditarMaterialSeleccionado);
            Btn("Duplicar", 80, DuplicarMaterial);
            Btn("Eliminar", 80, EliminarMaterial);
            barra.Controls.Add(new Label { Text = "Buscar:", AutoSize = true, Padding = new Padding(12, 8, 4, 0) });
            barra.Controls.Add(_txtBuscarMat);
            barra.Controls.Add(new Label { Text = "Rubro:", AutoSize = true, Padding = new Padding(10, 8, 4, 0) });
            barra.Controls.Add(_cmbFiltroRubro);
            Btn("Importar…", 90, ImportarCatalogoMateriales);
            Btn("Exportar…", 90, ExportarCatalogoMateriales);
            Btn("Restaurar", 90, RestaurarCatalogoMateriales);

            // Filtro por rubro: "(todos)" + los rubros
            _cmbFiltroRubro.Items.Clear();
            _cmbFiltroRubro.Items.Add("(todos)");
            foreach (var r in Enum.GetValues(typeof(RubroMaterial))) _cmbFiltroRubro.Items.Add(r);
            _cmbFiltroRubro.SelectedIndex = 0;
            _cmbFiltroRubro.SelectedIndexChanged += (_, _) => RefrescarCatMateriales();
            _txtBuscarMat.TextChanged += (_, _) => RefrescarCatMateriales();
            _gridCatMateriales.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditarMaterialSeleccionado(); };

            page.Controls.Add(_gridCatMateriales);
            page.Controls.Add(_lblContadorMat);
            page.Controls.Add(barra);
            return page;
        }

        private void ConfigurarGridCatMateriales()
        {
            _gridCatMateriales.Columns.Clear();
            void Col(string header, string prop, int w) =>
                _gridCatMateriales.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = w });
            Col("Código", nameof(Material.Codigo), 90);
            Col("Descripción", nameof(Material.Descripcion), 320);
            Col("Rubro", nameof(Material.Rubro), 120);
            Col("Unidad", nameof(Material.Unidad), 60);
            _gridCatMateriales.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Precio", DataPropertyName = nameof(Material.PrecioEfectivo), Width = 100, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2", Alignment = DataGridViewContentAlignment.MiddleRight } });
            _gridCatMateriales.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "APU", DataPropertyName = nameof(Material.TieneApu), Width = 50 });
        }

        /// <summary>Aplica el filtro de búsqueda/rubro y refresca la grilla del catálogo.</summary>
        private void RefrescarCatMateriales()
        {
            string q = _txtBuscarMat.Text.Trim().ToLowerInvariant();
            var filtrados = _proyecto.CatalogoMateriales.AsEnumerable();
            if (_cmbFiltroRubro.SelectedItem is RubroMaterial rubro)
                filtrados = filtrados.Where(m => m.Rubro == rubro);
            if (!string.IsNullOrEmpty(q))
                filtrados = filtrados.Where(m => m.Codigo.ToLowerInvariant().Contains(q) || m.Descripcion.ToLowerInvariant().Contains(q));

            var lista = filtrados.OrderBy(m => m.Rubro).ThenBy(m => m.Codigo).ToList();
            _gridCatMateriales.DataSource = null;
            _gridCatMateriales.DataSource = lista;
            _lblContadorMat.Text = $"{lista.Count} de {_proyecto.CatalogoMateriales.Count} materiales";
        }

        private Material? MaterialSeleccionado()
            => _gridCatMateriales.CurrentRow?.DataBoundItem as Material;

        private void NuevoMaterial()
        {
            var nuevo = new Material { Codigo = "", Descripcion = "", Rubro = RubroMaterial.Accesorios, Unidad = "u" };
            using var dlg = new FrmMaterial(nuevo, codigoEditable: true,
                existeCodigo: c => _proyecto.CatalogoMateriales.Any(m => m.Codigo.Equals(c, StringComparison.OrdinalIgnoreCase)));
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            _proyecto.CatalogoMateriales.Add(dlg.Material);
            RefrescarCatMateriales();
        }

        private void EditarMaterialSeleccionado()
        {
            var m = MaterialSeleccionado();
            if (m == null) { MessageBox.Show("Seleccione un material.", "LineCalc"); return; }
            using var dlg = new FrmMaterial(m, codigoEditable: false, existeCodigo: _ => false);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            RefrescarCatMateriales();
        }

        private void DuplicarMaterial()
        {
            var m = MaterialSeleccionado();
            if (m == null) { MessageBox.Show("Seleccione un material para duplicar.", "LineCalc"); return; }
            var copia = m.Clonar();
            // Código único: sufijo -COPIA / -COPIA2...
            string baseCod = copia.Codigo + "-COPIA";
            string nuevo = baseCod; int i = 2;
            while (_proyecto.CatalogoMateriales.Any(x => x.Codigo.Equals(nuevo, StringComparison.OrdinalIgnoreCase)))
                nuevo = baseCod + i++;
            copia.Codigo = nuevo;
            using var dlg = new FrmMaterial(copia, codigoEditable: true,
                existeCodigo: c => _proyecto.CatalogoMateriales.Any(x => x.Codigo.Equals(c, StringComparison.OrdinalIgnoreCase)));
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            _proyecto.CatalogoMateriales.Add(dlg.Material);
            RefrescarCatMateriales();
        }

        private void EliminarMaterial()
        {
            var m = MaterialSeleccionado();
            if (m == null) { MessageBox.Show("Seleccione un material.", "LineCalc"); return; }
            if (MessageBox.Show($"¿Eliminar el material «{m.Codigo} — {m.Descripcion}» del catálogo?", "LineCalc",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _proyecto.CatalogoMateriales.Remove(m);
            RefrescarCatMateriales();
        }

        private void RestaurarCatalogoMateriales()
        {
            if (MessageBox.Show("¿Restaurar el catálogo de materiales por defecto? Se perderán los cambios del catálogo actual.",
                "LineCalc", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            _proyecto.CatalogoMateriales = ComputoCalculator.CatalogoBase();
            RefrescarCatMateriales();
        }

        private TabPage TabConductores()
        {
            var page = new TabPage("Conductores");
            ConfigurarGridConductores();
            var panel = new Panel { Dock = DockStyle.Top, Height = 40 };
            var btnRestaurar = new Button { Text = "Restaurar catálogo", Width = 150, Left = 10, Top = 6 };
            btnRestaurar.Click += (_, _) => { _proyecto.CatalogoConductores = Conductor.CatalogoPorDefecto(); RefrescarConductores(); };
            panel.Controls.Add(btnRestaurar);
            page.Controls.Add(_gridConductores);
            page.Controls.Add(panel);
            return page;
        }

        // ============================ GRIDS ============================
        private void ConfigurarGridTrafos()
        {
            _gridTrafos.AutoGenerateColumns = false;
            _gridTrafos.Columns.Clear();
            _gridTrafos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", Name = "Id", Width = 60 });
            _gridTrafos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Distancia (km)", Name = "Distancia", Width = 100 });
            _gridTrafos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Usuarios Domic.", Name = "Domiciliarios", Width = 130 });
            _gridTrafos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "kW c/u (Dom.)", Name = "KwDom", Width = 100 });
            _gridTrafos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Usuarios Indust.", Name = "Industriales", Width = 130 });
            _gridTrafos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "kW c/u (Ind.)", Name = "KwInd", Width = 100 });
        }

        private void ConfigurarGridConductores()
        {
            _gridConductores.Columns.Clear();
            void Col(string header, string prop, int w) =>
                _gridConductores.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, DataPropertyName = prop, Width = w });
            Col("Nombre", nameof(Conductor.Nombre), 130);
            Col("Sección mm²", nameof(Conductor.SeccionMm2), 80);
            Col("Diám. mm", nameof(Conductor.DiametroMm), 70);
            Col("Peso kg/km", nameof(Conductor.PesoKgPorKm), 80);
            Col("Rotura kg", nameof(Conductor.CargaRoturaKg), 70);
            Col("R Ω/km", nameof(Conductor.ResistenciaOhmKm), 70);
            Col("X Ω/km", nameof(Conductor.ReactanciaOhmKm), 70);
            Col("E kg/mm²", nameof(Conductor.ModuloElasticidadKgMm2), 80);
            Col("I adm. (A)", nameof(Conductor.CorrienteAdmisibleA), 80);
        }

        // ============================ CARGA / GUARDA UI <-> PROYECTO ============================
        private void CargarProyectoEnUI(Proyecto p)
        {
            _proyecto = p;
            _txtNombre.Text = p.Datos.Nombre;
            _txtCliente.Text = p.Datos.Cliente;
            _txtObra.Text = p.Datos.Obra;
            _txtLocalidad.Text = p.Datos.Localidad;
            _txtProyectista.Text = p.Datos.Proyectista;
            _txtMatricula.Text = p.Datos.Matricula;
            _dtpFecha.Value = p.Datos.Fecha == default ? DateTime.Today : p.Datos.Fecha;
            _txtObs.Text = p.Datos.Observaciones;
            _numTension.Value = Clamp(p.TensionLineaV, _numTension.Minimum, _numTension.Maximum);
            _numPccRed.Value = Clamp(p.PotenciaCcRedMva, _numPccRed.Minimum, _numPccRed.Maximum);
            _numCostoKwh.Value = Clamp(p.CostoKwh, _numCostoKwh.Minimum, _numCostoKwh.Maximum);

            RefrescarConductores();
            RefrescarCatMateriales();
            _cmbConductor.SelectedItem = p.CatalogoConductores.FirstOrDefault(c => c.Nombre == p.ConductorSeleccionado);
            if (_cmbConductor.SelectedItem == null && _cmbConductor.Items.Count > 0) _cmbConductor.SelectedIndex = 0;

            _gridTrafos.Rows.Clear();
            foreach (var t in p.Transformadores)
            {
                int nDom = t.Usuarios.Count(u => u.Tipo == TipoUsuario.Domiciliario);
                int nInd = t.Usuarios.Count(u => u.Tipo == TipoUsuario.IndustrialPequeno);
                double kwDom = t.Usuarios.FirstOrDefault(u => u.Tipo == TipoUsuario.Domiciliario)?.PotenciaConectadaKw ?? 0;
                double kwInd = t.Usuarios.FirstOrDefault(u => u.Tipo == TipoUsuario.IndustrialPequeno)?.PotenciaConectadaKw ?? 0;
                _gridTrafos.Rows.Add(t.Id, t.DistanciaKm.ToString(), nDom.ToString(), kwDom.ToString(), nInd.ToString(), kwInd.ToString());
            }

            _canvas.Red = p.Red;
            _canvas.VanoGrillaM = (double)_numVanoRegla.Value;
            _canvas.CaidaPorNodo = new();
            _panelProps?.UsarRed(p.Red, p.Transformadores);
            _panelProps?.MostrarNodo(null);
            _canvas.EncuadrarTodo();

            _txtMoneda.Text = p.Presupuesto.Moneda;
            _numGG.Value = Clamp(p.Presupuesto.GastosGeneralesPorc, _numGG.Minimum, _numGG.Maximum);
            _numBeneficio.Value = Clamp(p.Presupuesto.BeneficioPorc, _numBeneficio.Minimum, _numBeneficio.Maximum);
            _numIva.Value = Clamp(p.Presupuesto.IvaPorc, _numIva.Minimum, _numIva.Maximum);
            CargarComputoEnGrid();
            RecalcularTotales();
        }

        private decimal Clamp(double v, decimal min, decimal max)
        {
            decimal d = (decimal)v;
            return d < min ? min : d > max ? max : d;
        }

        private void RefrescarConductores()
        {
            _gridConductores.DataSource = null;
            _gridConductores.DataSource = _proyecto.CatalogoConductores;
            var seleccion = _cmbConductor.SelectedItem as Conductor;
            _cmbConductor.DataSource = null;
            _cmbConductor.DataSource = _proyecto.CatalogoConductores.ToList();
            _cmbConductor.DisplayMember = nameof(Conductor.Nombre);
            if (seleccion != null)
                _cmbConductor.SelectedItem = _proyecto.CatalogoConductores.FirstOrDefault(c => c.Nombre == seleccion.Nombre);
        }

        private void GuardarUIaProyecto()
        {
            _proyecto.Datos.Nombre = _txtNombre.Text;
            _proyecto.Datos.Cliente = _txtCliente.Text;
            _proyecto.Datos.Obra = _txtObra.Text;
            _proyecto.Datos.Localidad = _txtLocalidad.Text;
            _proyecto.Datos.Proyectista = _txtProyectista.Text;
            _proyecto.Datos.Matricula = _txtMatricula.Text;
            _proyecto.Datos.Fecha = _dtpFecha.Value;
            _proyecto.Datos.Observaciones = _txtObs.Text;
            _proyecto.TensionLineaV = (double)_numTension.Value;
            _proyecto.PotenciaCcRedMva = (double)_numPccRed.Value;
            _proyecto.CostoKwh = (double)_numCostoKwh.Value;
            _proyecto.ConductorSeleccionado = (_cmbConductor.SelectedItem as Conductor)?.Nombre ?? _proyecto.ConductorSeleccionado;
            _proyecto.Transformadores = LeerTransformadoresDeGrid();

            _proyecto.Presupuesto.Items = LeerComputoDeGrid();
            _proyecto.Presupuesto.Moneda = string.IsNullOrWhiteSpace(_txtMoneda.Text) ? "$" : _txtMoneda.Text;
            _proyecto.Presupuesto.GastosGeneralesPorc = (double)_numGG.Value;
            _proyecto.Presupuesto.BeneficioPorc = (double)_numBeneficio.Value;
            _proyecto.Presupuesto.IvaPorc = (double)_numIva.Value;
        }

        private List<Transformador> LeerTransformadoresDeGrid()
        {
            var lista = new List<Transformador>();
            foreach (DataGridViewRow row in _gridTrafos.Rows)
            {
                if (row.IsNewRow || row.Cells["Id"].Value == null) continue;
                var trafo = new Transformador
                {
                    Id = row.Cells["Id"].Value?.ToString() ?? "",
                    DistanciaKm = ParseD(row.Cells["Distancia"].Value)
                };
                int nDom = (int)ParseD(row.Cells["Domiciliarios"].Value);
                double kwDom = ParseD(row.Cells["KwDom"].Value);
                int nInd = (int)ParseD(row.Cells["Industriales"].Value);
                double kwInd = ParseD(row.Cells["KwInd"].Value);
                for (int i = 0; i < nDom; i++)
                    trafo.Usuarios.Add(new UsuarioElectrico { Nombre = $"Dom{i + 1}", Tipo = TipoUsuario.Domiciliario, PotenciaConectadaKw = kwDom, FactorDemanda = 0.5 });
                for (int i = 0; i < nInd; i++)
                    trafo.Usuarios.Add(new UsuarioElectrico { Nombre = $"Ind{i + 1}", Tipo = TipoUsuario.IndustrialPequeno, PotenciaConectadaKw = kwInd, FactorDemanda = 0.8 });
                lista.Add(trafo);
            }
            return lista;
        }

        private static double ParseD(object? v)
            => double.TryParse(v?.ToString(), out double d) ? d : 0;

        // ============================ CÁLCULO ============================
        private void CalcularTodo()
        {
            try
            {
                GuardarUIaProyecto();
                _gridConductores.EndEdit();

                _ultimosTrafos = _proyecto.Transformadores;
                if (_ultimosTrafos.Count == 0) { MessageBox.Show("Cargue al menos un transformador.", "LineCalc"); return; }

                var conductor = _proyecto.ConductorActivo();
                double tension = _proyecto.TensionLineaV;

                // 1) Caída de tensión
                var caidaCalc = new CaidaTensionCalculator(conductor, tension);
                _ultimoResultado = caidaCalc.Calcular(_ultimosTrafos);
                _gridCaida.DataSource = _ultimoResultado.Tramos
                    .Select(t => new { Tramo = $"{t.DesdeKm}-{t.HastaKm} km", CorrienteA = Math.Round(t.CorrienteA, 2), CaidaV = Math.Round(t.CaidaTensionV, 2) })
                    .ToList();
                string resumenCaida = $"ΔV total = {_ultimoResultado.CaidaTensionTotalV:F2} V ({_ultimoResultado.CaidaTensionPorcentual:F3}%) — " +
                                      $"Cumple (<5%): {(_ultimoResultado.CumpleNormativa ? "SÍ" : "NO")}   |   " +
                                      string.Join("   ", _ultimosTrafos.Select(t => $"{t.Id}: {t.PotenciaNormalizadaKva()} kVA"));
                _lblResumen.Text = resumenCaida;
                _lblResumen2.Text = resumenCaida;

                // 2) Cortocircuito
                var ccCalc = new CortocircuitoCalculator(conductor, tension, _proyecto.PotenciaCcRedMva);
                _gridCc.DataSource = ccCalc.Perfil(_ultimosTrafos)
                    .Select(c => new { DistanciaKm = c.DistanciaKm, Icc3F_kA = Math.Round(c.CorrienteTrifasicaKa, 2), Icc1F_kA = Math.Round(c.CorrienteMonofasicaKa, 2), Z_Ohm = Math.Round(c.ImpedanciaTotalOhm, 3) })
                    .ToList();

                // 3) Protecciones
                var protCalc = new ProteccionCalculator(tension);
                _gridProt.DataSource = _ultimosTrafos.Select(t =>
                {
                    var iccMin = ccCalc.Calcular(t.DistanciaKm).CorrienteMonofasicaKa;
                    var p = protCalc.Seleccionar(t, iccMin);
                    return new { Trafo = p.TransformadorId, In_A = Math.Round(p.CorrienteNominalA, 1), Fusible_K = p.FusibleSeleccionadoA, Inrush_OK = p.CubreInrush, Sensib_OK = p.CumpleSensibilidad, Obs = p.Observacion };
                }).ToList();

                // 4) Cálculo mecánico (cambio de estado)
                var sobre = new SobrecargaCalculator();
                double vientoKgM = sobre.SobrecargaVientoKgM(conductor, (ZonaAEA)_cmbZona.SelectedItem!);
                var cambio = new CambioEstadoCalculator(conductor, (double)_numVanoRegla.Value);
                var estadoInicial = new EstadoConductor { Nombre = "Tendido", TemperaturaC = 16 };
                _gridMecanico.DataSource = cambio.Tabla(estadoInicial, (double)_numTendido.Value, CambioEstadoCalculator.EstadosTipicos(vientoKgM))
                    .Select(r => new { Estado = r.Estado.Nombre, Sigma_kgmm2 = Math.Round(r.TensionKgMm2, 2), Th_kg = Math.Round(r.TensionHorizontalKg, 1), Flecha_m = Math.Round(r.FlechaM, 2), Admisible = r.CumpleTensionAdmisible })
                    .ToList();

                // 5) Sección económica + pérdidas
                var seccion = new SeccionEconomicaCalculator(tension);
                _gridSeccion.DataSource = seccion.Evaluar(_proyecto.CatalogoConductores, _ultimosTrafos, _proyecto.CostoKwh)
                    .Select(e => new { Conductor = e.Conductor.Nombre, Seccion = e.Conductor.SeccionMm2, DV_pct = Math.Round(e.CaidaTensionPorcentual, 2), Imax_A = Math.Round(e.CorrienteMaximaA, 1), Ampacidad = e.CumpleAmpacidad, Apto = e.Apto, Perdidas_anio = Math.Round(e.CostoPerdidasAnual, 0) })
                    .ToList();
                var recomendado = seccion.Recomendar(_proyecto.CatalogoConductores, _ultimosTrafos, _proyecto.CostoKwh);
                var ampCalc = new AmpacidadPerdidasCalculator(conductor, tension);
                var perdidas = ampCalc.PerdidasTotales(_ultimoResultado, costoKwh: _proyecto.CostoKwh);
                _lblPerdidas.Text = $"Pérdidas conductor actual: {perdidas.PerdidaPotenciaKw:F3} kW pico | {perdidas.PerdidaEnergiaKwhAnio:F0} kWh/año | ${perdidas.CostoAnual:F0}/año   " +
                                    $"=> Recomendado: {recomendado?.Conductor.Nombre ?? "ninguno cumple"}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error en el cálculo: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ============================ PERSISTENCIA ============================
        private void AbrirProyecto()
        {
            using var ofd = new OpenFileDialog { Filter = "Proyecto LineCalc|*.lcalc;*.json", Title = "Abrir proyecto" };
            if (ofd.ShowDialog() != DialogResult.OK) return;
            try
            {
                CargarProyectoEnUI(Proyecto.Abrir(ofd.FileName));
                _rutaArchivo = ofd.FileName;
                CalcularTodo();
            }
            catch (Exception ex) { MessageBox.Show($"No se pudo abrir: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void GuardarProyecto(bool comoNuevo)
        {
            GuardarUIaProyecto();
            if (comoNuevo || _rutaArchivo == null)
            {
                using var sfd = new SaveFileDialog { Filter = "Proyecto LineCalc|*.lcalc", FileName = $"{_proyecto.Datos.Nombre}.lcalc" };
                if (sfd.ShowDialog() != DialogResult.OK) return;
                _rutaArchivo = sfd.FileName;
            }
            try
            {
                _proyecto.GuardarEn(_rutaArchivo);
                MessageBox.Show("Proyecto guardado.", "LineCalc");
            }
            catch (Exception ex) { MessageBox.Show($"No se pudo guardar: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        /// <summary>Arma el paquete de resultados completo con los parámetros actuales de la UI.</summary>
        private ResultadosProyecto ArmarResultados()
        {
            GuardarUIaProyecto();
            return ResultadosProyecto.Calcular(_proyecto,
                vanoReglaM: (double)_numVanoRegla.Value,
                tensionTendidoKgMm2: (double)_numTendido.Value,
                zona: (ZonaAEA)_cmbZona.SelectedItem!);
        }

        private void ExportarExcel()
        {
            if (_ultimoResultado == null) { MessageBox.Show("Primero calcule (Calcular todo)."); return; }
            using var sfd = new SaveFileDialog { Filter = "Excel|*.xlsx", FileName = "Calculo_Linea.xlsx" };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try
            {
                new ExcelExporter().ExportarProyectoCompleto(sfd.FileName, ArmarResultados());
                MessageBox.Show("Exportado correctamente.");
            }
            catch (Exception ex) { MessageBox.Show($"No se pudo exportar: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ExportarPdf()
        {
            if (_ultimoResultado == null) { MessageBox.Show("Primero calcule (Calcular todo)."); return; }
            using var sfd = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = "Memoria_Tecnica.pdf" };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try
            {
                new PdfExporter().ExportarMemoriaCompleta(sfd.FileName, ArmarResultados());
                MessageBox.Show("Exportado correctamente.");
            }
            catch (Exception ex) { MessageBox.Show($"No se pudo exportar: {ex.Message}", "LineCalc", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        // ============================ EJEMPLO ============================
        private static Proyecto NuevoProyectoEjemplo()
        {
            var p = new Proyecto
            {
                Datos = new DatosProyecto { Nombre = "Línea MT 13,2kV EDESE", Obra = "Electrificación rural", Localidad = "Santiago del Estero" },
                TensionLineaV = 13200
            };
            p.Transformadores.Add(new Transformador
            {
                Id = "T1", DistanciaKm = 4,
                Usuarios = Enumerable.Range(1, 5).Select(i => new UsuarioElectrico { Nombre = $"Dom{i}", Tipo = TipoUsuario.Domiciliario, PotenciaConectadaKw = 3, FactorDemanda = 0.5 }).ToList()
            });
            p.Transformadores.Add(new Transformador
            {
                Id = "T2", DistanciaKm = 7,
                Usuarios = Enumerable.Range(1, 10).Select(i => new UsuarioElectrico { Nombre = $"Dom{i}", Tipo = TipoUsuario.Domiciliario, PotenciaConectadaKw = 3, FactorDemanda = 0.5 })
                    .Concat(Enumerable.Range(1, 2).Select(i => new UsuarioElectrico { Nombre = $"Ind{i}", Tipo = TipoUsuario.IndustrialPequeno, PotenciaConectadaKw = 15, FactorDemanda = 0.8 })).ToList()
            });

            // Traza de ejemplo (coordenadas en metros, alineada a la grilla de 100 m):
            // N0(alim) --400m-- N1(deriv) --300m-- N2[T1]   ramal  N1 --300m-- N3[T2]
            p.Red.Nodos.Add(new Nodo { Id = "N0", X = 0, Y = 0, Tipo = TipoNodo.Alimentacion });
            p.Red.Nodos.Add(new Nodo { Id = "N1", X = 400, Y = 0, Tipo = TipoNodo.Derivacion });
            p.Red.Nodos.Add(new Nodo { Id = "N2", X = 700, Y = 0, Tipo = TipoNodo.Terminal, TransformadorId = "T1" });
            p.Red.Nodos.Add(new Nodo { Id = "N3", X = 400, Y = 300, Tipo = TipoNodo.Terminal, TransformadorId = "T2" });
            p.Red.Tramos.Add(new Tramo { DesdeNodoId = "N0", HastaNodoId = "N1", Tipo = TipoTramo.Recta });
            p.Red.Tramos.Add(new Tramo { DesdeNodoId = "N1", HastaNodoId = "N2", Tipo = TipoTramo.Recta });
            p.Red.Tramos.Add(new Tramo { DesdeNodoId = "N1", HastaNodoId = "N3", Tipo = TipoTramo.Recta });
            return p;
        }
    }
}
