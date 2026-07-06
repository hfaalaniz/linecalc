namespace LineCalc.WinForms
{
    /// <summary>
    /// Contenedor que aloja un control (p. ej. el panel de propiedades) y le da una barra de título
    /// con controles para: acoplar/flotar y fijar/auto-ocultar (pin). Estados:
    ///  - Acoplado + pineado: ocupa su lugar en el host (dock derecho).
    ///  - Acoplado + despineado: se colapsa a una franja lateral y se despliega al pasar el mouse.
    ///  - Flotante: se traslada a una ventana sin marco arrastrable sobre la app.
    /// </summary>
    public class PanelAcoplable : UserControl
    {
        private readonly Control _contenido;
        private readonly string _titulo;

        private readonly Panel _barra = new() { Dock = DockStyle.Top, Height = 26, BackColor = System.Drawing.Color.FromArgb(60, 66, 78) };
        private readonly Label _lblTitulo = new() { Dock = DockStyle.Fill, ForeColor = System.Drawing.Color.White, TextAlign = System.Drawing.ContentAlignment.MiddleLeft, Padding = new System.Windows.Forms.Padding(8, 0, 0, 0), Font = new System.Drawing.Font("Segoe UI", 8.5f, System.Drawing.FontStyle.Bold) };
        private readonly Button _btnPin = new() { Dock = DockStyle.Right, Width = 26, FlatStyle = FlatStyle.Flat, Text = "📌", ForeColor = System.Drawing.Color.White };
        private readonly Button _btnFloat = new() { Dock = DockStyle.Right, Width = 26, FlatStyle = FlatStyle.Flat, Text = "⧉", ForeColor = System.Drawing.Color.White };

        // Host donde el panel va acoplado (normalmente el Panel2 del SplitContainer)
        private Control? _host;
        private SplitContainer? _splitContainer;   // para colapsar el panel al auto-ocultar
        private int _anchoDockGuardado = 300;

        private FloatingForm? _ventanaFlotante;
        private bool _pineado = true;
        private bool _flotante;
        private bool _autoExpandido;   // desplegado temporalmente por hover al estar despineado

        // Franja lateral que aparece cuando está despineado y colapsado
        private readonly Panel _franja = new() { Dock = DockStyle.Fill, BackColor = System.Drawing.Color.FromArgb(60, 66, 78), Cursor = Cursors.Hand };

        public PanelAcoplable(Control contenido, string titulo)
        {
            _contenido = contenido;
            _titulo = titulo;
            _lblTitulo.Text = titulo;

            foreach (var b in new[] { _btnPin, _btnFloat })
            {
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(90, 96, 110);
            }
            _btnPin.Click += (_, _) => TogglePin();
            _btnFloat.Click += (_, _) => ToggleFloat();

            _barra.Controls.Add(_lblTitulo);
            _barra.Controls.Add(_btnFloat);
            _barra.Controls.Add(_btnPin);

            // Arrastre de la barra: si está acoplado y se arrastra, pasa a flotante
            _barra.MouseDown += Barra_MouseDown;
            _lblTitulo.MouseDown += Barra_MouseDown;

            _contenido.Dock = DockStyle.Fill;
            Controls.Add(_contenido);
            Controls.Add(_barra);

            // Franja lateral (auto-hide): título vertical + hover para expandir
            _franja.Paint += Franja_Paint;
            _franja.MouseEnter += (_, _) => { if (!_pineado && !_flotante) ExpandirTemporal(); };
            _franja.Click += (_, _) => TogglePin();

            ActualizarTooltips();
        }

        /// <summary>Vincula el host de acople y el split que se colapsa al auto-ocultar.</summary>
        public void ConfigurarHost(Control host, SplitContainer split, int anchoDock)
        {
            _host = host;
            _splitContainer = split;
            _anchoDockGuardado = anchoDock;
        }

        private void ActualizarTooltips()
        {
            var tip = new ToolTip();
            tip.SetToolTip(_btnPin, _pineado ? "Auto-ocultar (despinear)" : "Fijar (pinear)");
            tip.SetToolTip(_btnFloat, _flotante ? "Acoplar" : "Desacoplar (flotar)");
            _btnPin.Text = _pineado ? "📌" : "📍";
        }

        // ---------------- PIN / AUTO-HIDE ----------------
        private void TogglePin()
        {
            if (_flotante) return; // el pin no aplica en flotante
            _pineado = !_pineado;
            _autoExpandido = false;
            AplicarEstadoDock();
            ActualizarTooltips();
        }

        private void ExpandirTemporal()
        {
            _autoExpandido = true;
            AplicarEstadoDock();
        }

        /// <summary>Colapsa (al perder el foco/hover) si está despineado.</summary>
        public void ColapsarSiCorresponde()
        {
            if (!_flotante && !_pineado && _autoExpandido)
            {
                _autoExpandido = false;
                AplicarEstadoDock();
            }
        }

        private void AplicarEstadoDock()
        {
            if (_host == null || _splitContainer == null) return;
            bool mostrar = _pineado || _autoExpandido;

            // Alternar entre mostrar el panel completo o solo la franja lateral
            _host.SuspendLayout();
            _host.Controls.Clear();
            if (mostrar)
            {
                _host.Controls.Add(this);
                Dock = DockStyle.Fill;
                try { _splitContainer.SplitterDistance = Math.Max(50, _splitContainer.Width - _anchoDockGuardado); } catch { }
                _splitContainer.Panel2MinSize = 0;
            }
            else
            {
                _host.Controls.Add(_franja);
                try { _splitContainer.SplitterDistance = Math.Max(50, _splitContainer.Width - 24); } catch { }
            }
            _host.ResumeLayout();
        }

        private void Franja_Paint(object? sender, PaintEventArgs e)
        {
            // Título rotado 90° en la franja lateral
            var g = e.Graphics;
            g.TranslateTransform(16, _franja.Height - 8);
            g.RotateTransform(-90);
            using var brush = new System.Drawing.SolidBrush(System.Drawing.Color.White);
            g.DrawString("▸ " + _titulo, new System.Drawing.Font("Segoe UI", 8.5f, System.Drawing.FontStyle.Bold), brush, 0, 0);
            g.ResetTransform();
        }

        // ---------------- FLOAT / DOCK ----------------
        private void ToggleFloat()
        {
            if (_flotante) Acoplar();
            else Flotar(Cursor.Position);
        }

        private void Barra_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_flotante) return; // en flotante, el arrastre lo maneja la ventana
            // Arrastrar la barra desde el estado acoplado inicia el modo flotante
            Flotar(Cursor.Position);
            _ventanaFlotante?.IniciarArrastre();
        }

        private void Flotar(System.Drawing.Point ubicacion)
        {
            if (_flotante || _host == null) return;

            // Capturar el formulario principal ANTES de reparentar (después, FindForm() subiría
            // por el árbol de la propia ventana flotante y provocaría una referencia circular).
            var formularioPrincipal = FindForm();

            _flotante = true;

            // Si el panel estaba en modo franja (auto-hide), asegurar que 'this' esté disponible
            if (_host.Controls.Contains(_franja)) _host.Controls.Remove(_franja);
            if (_host.Controls.Contains(this)) _host.Controls.Remove(this);
            _splitContainer!.Panel2Collapsed = true;

            _ventanaFlotante = new FloatingForm(this, _titulo)
            {
                StartPosition = FormStartPosition.Manual,
                Location = new System.Drawing.Point(ubicacion.X - 40, ubicacion.Y - 12),
                Size = new System.Drawing.Size(Math.Max(260, _anchoDockGuardado), 380)
            };
            if (formularioPrincipal != null && formularioPrincipal != _ventanaFlotante)
                _ventanaFlotante.Owner = formularioPrincipal;
            _ventanaFlotante.SolicitaAcoplar += Acoplar;
            Dock = DockStyle.Fill;
            _ventanaFlotante.Show();
            ActualizarTooltips();
        }

        private void Acoplar()
        {
            if (!_flotante) return;
            _flotante = false;

            _ventanaFlotante?.LiberarContenido();
            _ventanaFlotante?.Close();
            _ventanaFlotante = null;

            _splitContainer!.Panel2Collapsed = false;
            AplicarEstadoDock();
            ActualizarTooltips();
        }
    }

    /// <summary>Ventana sin marco que aloja un PanelAcoplable en modo flotante.</summary>
    public class FloatingForm : Form
    {
        private readonly Control _contenido;
        private bool _arrastrando;
        private System.Drawing.Point _offset;

        public event Action? SolicitaAcoplar;

        public FloatingForm(Control contenido, string titulo)
        {
            _contenido = contenido;
            Text = titulo;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            ShowInTaskbar = false;
            MinimumSize = new System.Drawing.Size(220, 200);

            contenido.Dock = DockStyle.Fill;
            Controls.Add(contenido);

            // Doble clic en el título de la ventana re-acopla
            DoubleClick += (_, _) => SolicitaAcoplar?.Invoke();
        }

        /// <summary>Permite arrastrar la ventana inmediatamente tras crearla (drag continuo desde el dock).</summary>
        public void IniciarArrastre()
        {
            _arrastrando = true;
            _offset = new System.Drawing.Point(40, 12);
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_arrastrando)
                Location = new System.Drawing.Point(Cursor.Position.X - _offset.X, Cursor.Position.Y - _offset.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _arrastrando = false;
            Capture = false;
        }

        /// <summary>Devuelve el contenido al llamador antes de cerrar (para re-acoplarlo).</summary>
        public void LiberarContenido()
        {
            if (Controls.Contains(_contenido)) Controls.Remove(_contenido);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Cerrar la ventana flotante equivale a re-acoplar el panel
            if (Controls.Contains(_contenido))
            {
                e.Cancel = true;
                SolicitaAcoplar?.Invoke();
            }
            base.OnFormClosing(e);
        }
    }
}
