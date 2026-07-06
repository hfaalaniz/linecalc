using LineCalc.Core.Models;

namespace LineCalc.WinForms
{
    /// <summary>Diálogo para editar el análisis de precio unitario (APU) de un ítem.</summary>
    public class FrmApu : Form
    {
        private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, AllowUserToAddRows = true, AutoGenerateColumns = false };
        private readonly Label _lblTotal = new() { Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 15, 0), Font = new Font("Segoe UI", 10, FontStyle.Bold) };
        private readonly string _moneda;

        /// <summary>Componentes resultantes tras aceptar el diálogo.</summary>
        public List<ComponenteApu> Componentes { get; private set; } = new();
        /// <summary>Precio unitario calculado a partir del APU.</summary>
        public double PrecioCalculado { get; private set; }

        public FrmApu(string codigo, string descripcion, List<ComponenteApu> actual, string moneda)
        {
            _moneda = string.IsNullOrWhiteSpace(moneda) ? "$" : moneda;
            Text = $"APU — {codigo} {descripcion}";
            Width = 720; Height = 460;
            StartPosition = FormStartPosition.CenterParent;

            ConfigurarGrid();
            foreach (var c in actual)
                _grid.Rows.Add(c.Descripcion, c.Tipo, c.Unidad, c.Cantidad.ToString(), c.PrecioUnitario.ToString(), c.Rendimiento.ToString(), c.Costo.ToString("N2"));

            _grid.CellEndEdit += (_, _) => Recalcular();

            var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 6, 10, 0) };
            var btnOk = new Button { Text = "Aceptar", Width = 100, DialogResult = DialogResult.OK };
            btnOk.Click += (_, _) => { LeerGrid(); };
            var btnCancel = new Button { Text = "Cancelar", Width = 100, DialogResult = DialogResult.Cancel };
            panel.Controls.Add(btnOk);
            panel.Controls.Add(btnCancel);
            AcceptButton = btnOk;
            CancelButton = btnCancel;

            var info = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(10, 8, 0, 0), Text = "El costo de cada insumo = Cantidad × Precio unitario × Rendimiento.\nEl precio del ítem será la suma de todos los insumos." };

            Controls.Add(_grid);
            Controls.Add(_lblTotal);
            Controls.Add(panel);
            Controls.Add(info);
            Recalcular();
        }

        private void ConfigurarGrid()
        {
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Insumo", Name = "Descripcion", Width = 240 });
            var colTipo = new DataGridViewComboBoxColumn { HeaderText = "Tipo", Name = "Tipo", Width = 100 };
            colTipo.DataSource = Enum.GetValues(typeof(TipoComponenteApu));
            _grid.Columns.Add(colTipo);
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Unidad", Name = "Unidad", Width = 60 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Cantidad", Name = "Cantidad", Width = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "P. Unitario", Name = "Precio", Width = 80 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Rendim.", Name = "Rendimiento", Width = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Costo", Name = "Costo", Width = 90, ReadOnly = true });
        }

        private static double ParseD(object? v) => double.TryParse(v?.ToString(), out double d) ? d : 0;

        private void Recalcular()
        {
            double total = 0;
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.IsNewRow || row.Cells["Descripcion"].Value == null) continue;
                double rend = ParseD(row.Cells["Rendimiento"].Value);
                if (rend <= 0) rend = 1;
                double costo = ParseD(row.Cells["Cantidad"].Value) * ParseD(row.Cells["Precio"].Value) * rend;
                row.Cells["Costo"].Value = costo.ToString("N2");
                total += costo;
            }
            PrecioCalculado = total;
            _lblTotal.Text = $"Precio unitario del ítem: {_moneda}{total:N2}";
        }

        private void LeerGrid()
        {
            var lista = new List<ComponenteApu>();
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.IsNewRow || row.Cells["Descripcion"].Value == null) continue;
                Enum.TryParse<TipoComponenteApu>(row.Cells["Tipo"].Value?.ToString(), out var tipo);
                double rend = ParseD(row.Cells["Rendimiento"].Value);
                lista.Add(new ComponenteApu
                {
                    Descripcion = row.Cells["Descripcion"].Value?.ToString() ?? "",
                    Tipo = tipo,
                    Unidad = row.Cells["Unidad"].Value?.ToString() ?? "u",
                    Cantidad = ParseD(row.Cells["Cantidad"].Value),
                    PrecioUnitario = ParseD(row.Cells["Precio"].Value),
                    Rendimiento = rend <= 0 ? 1 : rend
                });
            }
            Componentes = lista;
            PrecioCalculado = lista.Sum(c => c.Costo);
        }
    }
}
