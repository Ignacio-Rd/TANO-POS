using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Negocio_;
using Dominio;
using TPFinalNivel2_RuizDiaz.Diseno;

namespace TPFinalNivel2_RuizDiaz
{
    // Historial de un deudor: sus compras fiadas (con el pago parcial y lo que realmente quedó fiado) y sus pagos,
    // con el saldo después de cada movimiento. Al elegir una compra se ven sus productos a la derecha.
    public partial class DetalleDeCompra : Form
    {
        private readonly Cliente cliente;
        private readonly Label _lblSaldo = new Label();

        public DetalleDeCompra(Cliente clienteRecibido)
        {
            InitializeComponent();
            this.cliente = clienteRecibido;
            this.Text = "Historial de " + cliente.Nombre;
            ArmarPantalla();
            Diseno.Estilizador.Aplicar(this);
            _lblSaldo.Font = Tema.Fuente(13f, true);
        }

        private void ArmarPantalla()
        {
            ClientSize = new Size(1060, 470);

            _lblSaldo.AutoSize = false;
            _lblSaldo.Location = new Point(24, 12);
            _lblSaldo.Size = new Size(1012, 30);
            _lblSaldo.TextAlign = ContentAlignment.MiddleLeft;

            var ayuda = new Label
            {
                Text = "Pagó = lo que entregó.   " +
                       "Fió = lo que realmente quedó debiendo de esa compra.   Saldo pendiente = lo que debía después de cada movimiento.",
                AutoSize = false,
                Location = new Point(24, 42),
                Size = new Size(1012, 22),
                ForeColor = Tema.TextoSuave
            };

            var tituloMovimientos = new Label { Text = "MOVIMIENTOS", AutoSize = false, Location = new Point(24, 70), Size = new Size(300, 20), ForeColor = Tema.TextoSuave };
            var tituloProductos = new Label { Text = "PRODUCTOS DE LA COMPRA ELEGIDA", AutoSize = false, Location = new Point(724, 70), Size = new Size(312, 20), ForeColor = Tema.TextoSuave };

            dgvHistorial.SetBounds(24, 92, 684, 356);
            DgvDetalle.SetBounds(724, 92, 312, 356);

            foreach (DataGridView grilla in new[] { dgvHistorial, DgvDetalle })
            {
                grilla.ReadOnly = true;
                grilla.AllowUserToAddRows = false;
                grilla.AllowUserToDeleteRows = false;
                grilla.AllowUserToResizeRows = false;
                grilla.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
                grilla.MultiSelect = false;
                grilla.RowHeadersVisible = false;
            }

            Controls.Add(_lblSaldo);
            Controls.Add(ayuda);
            Controls.Add(tituloMovimientos);
            Controls.Add(tituloProductos);
        }

        private void FrmHistorialDelDeudor_Load_1(object sender, EventArgs e)
        {
            try
            {
                List<MovimientoCuenta> movimientos = new ClienteNegocio().ListarHistorialMantenimiento(cliente.Id);
                dgvHistorial.DataSource = movimientos;
                ArmarColumnasHistorial();

                decimal saldo = movimientos.Count > 0 ? movimientos[0].Saldo : 0m;   // el primero es el más nuevo
                _lblSaldo.Text = saldo > 0 ? "Debe hoy: " + saldo.ToString("C2")
                               : saldo < 0 ? "Tiene a favor: " + (-saldo).ToString("C2")
                               : "No debe nada";
                _lblSaldo.ForeColor = saldo > 0 ? Color.Red : Color.Green;
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Historial del deudor");
                MessageBox.Show("No se pudo cargar el historial: " + ex.Message, "Historial", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ArmarColumnasHistorial()
        {
            Columna(dgvHistorial, "Fecha", 140, "dd/MM/yy HH:mm", false);
            Columna(dgvHistorial, "Tipo", 140, null, false);
            Columna(dgvHistorial, "Compra", 80, "N2", true);
            Columna(dgvHistorial, "Pago", 80, "N2", true);
            Columna(dgvHistorial, "Fio", 80, "N2", true);
            Columna(dgvHistorial, "Saldo", 110, "N2", true);
            foreach (string oculta in new[] { "IdVenta", "EsFiado", "CambioDeuda" })
                if (dgvHistorial.Columns[oculta] != null)
                    dgvHistorial.Columns[oculta].Visible = false;
        }

        private static void Columna(DataGridView grilla, string nombre, int peso, string formato, bool numero)
        {
            DataGridViewColumn c = grilla.Columns[nombre];
            if (c == null)
                return;

            c.FillWeight = peso;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            if (formato != null)
                c.DefaultCellStyle.Format = formato;
            if (numero)
            {
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
        }

        // Compras fiadas en rojo, pagos en verde (también al estar elegidas).
        private void dgvHistorial_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            var mov = dgvHistorial.Rows[e.RowIndex].DataBoundItem as MovimientoCuenta;
            if (mov == null)
                return;

            Color color = mov.EsFiado ? Color.Red : Color.Green;
            e.CellStyle.ForeColor = color;
            e.CellStyle.SelectionForeColor = color;

            // Lo que realmente quedó fiado, resaltado.
            if (mov.EsFiado && dgvHistorial.Columns[e.ColumnIndex].Name == "Fio")
                e.CellStyle.Font = Tema.Fuente(10f, true);
        }

        private void dgvHistorial_SelectionChanged(object sender, EventArgs e)
        {
            var seleccionado = dgvHistorial.CurrentRow?.DataBoundItem as MovimientoCuenta;

            // Solo las compras fiadas tienen productos; un pago no.
            if (seleccionado == null || !seleccionado.EsFiado)
            {
                DgvDetalle.DataSource = null;
                return;
            }

            try
            {
                DgvDetalle.DataSource = new ClienteNegocio().ObtenerDetalleFiadoPorIdVenta(seleccionado.IdVenta);
                foreach (string oculta in new[] { "Articulo", "Venta", "Id", "IdVenta", "IdProducto", "PrecioCostoUnitario", "PrecioVentaUnitario" })
                    if (DgvDetalle.Columns[oculta] != null)
                        DgvDetalle.Columns[oculta].Visible = false;

                Titulo(DgvDetalle, "Cantidad", "Cant.", 65, null, true);
                Titulo(DgvDetalle, "Monto", "Importe", 90, "N2", true);
                Titulo(DgvDetalle, "NombreProducto", "Producto", 160, null, false);
                if (DgvDetalle.Columns["NombreProducto"] != null)
                    DgvDetalle.Columns["NombreProducto"].DisplayIndex = 0;
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Historial del deudor: productos de la compra");
                DgvDetalle.DataSource = null;
            }
        }

        private static void Titulo(DataGridView grilla, string nombre, string texto, int peso, string formato, bool numero)
        {
            DataGridViewColumn c = grilla.Columns[nombre];
            if (c == null)
                return;

            c.HeaderText = texto;
            Columna(grilla, nombre, peso, formato, numero);
        }
    }
}
