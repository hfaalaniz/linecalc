using LineCalc.Core.Models;

namespace LineCalc.WinForms
{
    /// <summary>Diálogo para crear o editar un material del catálogo maestro.</summary>
    public class FrmMaterial : Form
    {
        private readonly TextBox _txtCodigo = new() { Width = 200 };
        private readonly TextBox _txtDescripcion = new() { Width = 320 };
        private readonly ComboBox _cmbRubro = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        private readonly TextBox _txtUnidad = new() { Width = 80, Text = "u" };
        private readonly NumericUpDown _numPrecio = new() { DecimalPlaces = 2, Minimum = 0, Maximum = 100_000_000, Width = 140, Increment = 10 };
        private readonly Label _lblApu = new() { AutoSize = true, ForeColor = System.Drawing.Color.DimGray };

        private readonly Material _material;
        private readonly bool _codigoEditable;
        private readonly Func<string, bool> _existeCodigo;

        /// <summary>El material resultante (el mismo objeto recibido, ya actualizado).</summary>
        public Material Material => _material;

        /// <param name="material">Material a editar (o uno nuevo para crear).</param>
        /// <param name="codigoEditable">Falso al editar (el código es la clave y no cambia).</param>
        /// <param name="existeCodigo">Valida que el código no esté repetido (para nuevos).</param>
        public FrmMaterial(Material material, bool codigoEditable, Func<string, bool> existeCodigo)
        {
            _material = material;
            _codigoEditable = codigoEditable;
            _existeCodigo = existeCodigo;

            Text = codigoEditable ? "Nuevo material" : $"Editar material — {material.Codigo}";
            Width = 480; Height = 320;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;

            _cmbRubro.DataSource = Enum.GetValues(typeof(RubroMaterial));

            // Cargar valores
            _txtCodigo.Text = material.Codigo;
            _txtCodigo.ReadOnly = !codigoEditable;
            _txtDescripcion.Text = material.Descripcion;
            _cmbRubro.SelectedItem = material.Rubro;
            _txtUnidad.Text = material.Unidad;
            _numPrecio.Value = (decimal)Math.Clamp(material.PrecioUnitario, 0, 100_000_000);
            _numPrecio.Enabled = !material.TieneApu; // si tiene APU, el precio se deriva
            ActualizarApuInfo();

            var tabla = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true, Padding = new Padding(12) };
            void Fila(string et, Control c) { tabla.Controls.Add(new Label { Text = et, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 5, 10, 0) }); tabla.Controls.Add(c); }
            Fila("Código:", _txtCodigo);
            Fila("Descripción:", _txtDescripcion);
            Fila("Rubro:", _cmbRubro);
            Fila("Unidad:", _txtUnidad);
            Fila("Precio unitario:", _numPrecio);
            Fila("APU:", _lblApu);

            var btnApu = new Button { Text = "Editar APU…", Width = 120 };
            btnApu.Click += (_, _) => EditarApu();

            var btnOk = new Button { Text = "Aceptar", Width = 100, DialogResult = DialogResult.OK };
            btnOk.Click += (_, _) => { if (!Guardar()) { DialogResult = DialogResult.None; } };
            var btnCancel = new Button { Text = "Cancelar", Width = 100, DialogResult = DialogResult.Cancel };

            var panelBotones = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 12, 0) };
            panelBotones.Controls.Add(btnOk);
            panelBotones.Controls.Add(btnCancel);
            panelBotones.Controls.Add(btnApu);
            AcceptButton = btnOk; CancelButton = btnCancel;

            Controls.Add(tabla);
            Controls.Add(panelBotones);
        }

        private void ActualizarApuInfo()
        {
            _lblApu.Text = _material.TieneApu
                ? $"{_material.Apu.Count} insumos → precio ${_material.PrecioEfectivo:N2} (derivado)"
                : "sin APU (precio directo)";
        }

        private void EditarApu()
        {
            using var dlg = new FrmApu(_txtCodigo.Text, _txtDescripcion.Text, _material.Apu, "$");
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            _material.Apu = dlg.Componentes;
            _material.ActualizarPrecioDesdeApu();
            _numPrecio.Value = (decimal)Math.Clamp(_material.PrecioUnitario, 0, 100_000_000);
            _numPrecio.Enabled = !_material.TieneApu;
            ActualizarApuInfo();
        }

        private bool Guardar()
        {
            string codigo = _txtCodigo.Text.Trim();
            if (string.IsNullOrWhiteSpace(codigo)) { MessageBox.Show("El código es obligatorio.", "LineCalc"); return false; }
            if (_codigoEditable && _existeCodigo(codigo)) { MessageBox.Show("Ya existe un material con ese código.", "LineCalc"); return false; }
            if (string.IsNullOrWhiteSpace(_txtDescripcion.Text)) { MessageBox.Show("La descripción es obligatoria.", "LineCalc"); return false; }

            _material.Codigo = codigo;
            _material.Descripcion = _txtDescripcion.Text.Trim();
            _material.Rubro = (RubroMaterial)_cmbRubro.SelectedItem!;
            _material.Unidad = string.IsNullOrWhiteSpace(_txtUnidad.Text) ? "u" : _txtUnidad.Text.Trim();
            if (!_material.TieneApu) _material.PrecioUnitario = (double)_numPrecio.Value;
            return true;
        }
    }
}
