using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Negocios;
using Negocio_;
using Dominio;
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace TPFinalNivel2_RuizDiaz
{
    // Fiar una venta: toda la compra queda a nombre del deudor. Si en el momento entrega una parte ("PAGA AHORA"),
    // se registra como un pago a cuenta de su deuda con el método elegido, y a la deuda se le suma solo lo que falta.
    // Ej.: se lleva $ 2.400 y paga $ 1.000 en efectivo -> a la deuda se le suman $ 1.400 y los $ 1.000 entran a la caja.
    public partial class FIADO : Form
    {
        private decimal montoActualCompra;
        private ClienteNegocio clienteNegocio = new ClienteNegocio();
        private List<Articulos> _listaArticulos;
        private string _nombreMetodo;
        private decimal _subtotalSinRecargo;
        decimal totalacum;
        int metodopago;
        TICKET _ticketParaImprimir;
        int ID;

        // Deuda del deudor elegido antes de esta compra (null mientras no se elige ninguno).
        private decimal? _deudaActual;

        // Lo que el cliente se lleva, agrupado por producto (solo para mostrarlo).
        private class LineaLlevada
        {
            public string Producto;
            public int Cantidad;
            public decimal Precio;
        }

        private List<LineaLlevada> _lineas = new List<LineaLlevada>();

        public FIADO(decimal montoTotal, decimal subtotal, List<Articulos> lista, int idMetodo, string nombreMetodo, int idventa)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
            lblSeLeSuma.Font = Diseno.Tema.Fuente(11f, true);
            this.montoActualCompra = montoTotal;
            _listaArticulos = lista;
            _nombreMetodo = nombreMetodo;
            _subtotalSinRecargo = subtotal;
            totalacum = montoTotal;
            metodopago = idMetodo;
            ID = idventa;

            _lineas = (lista ?? new List<Articulos>())
                .Where(a => a != null)
                .GroupBy(a => a.Id)
                .Select(g => new LineaLlevada
                {
                    Producto = g.First().Nombre,
                    Cantidad = g.Count(),
                    Precio = g.First().Precio
                })
                .ToList();

            ConfigurarGrilla();
            txtPagaAhora.Text = string.Empty;     // vacío = no paga nada ahora: se fía todo
            ActualizarResumenDeCompra();
        }

        private void FIADO_Load(object sender, EventArgs e)
        {
            this.KeyPreview = true;
            CargarComboDeudores();
            lblEstadoDeuda.Text = "----";
            lblDeuda.Text = "----";
            CargarMetodosDePagoInmediato();
            ActualizarResumenDeCompra();
        }

        // Con qué paga lo que entrega ahora (todos los métodos menos FIADO; arranca en Efectivo).
        private void CargarMetodosDePagoInmediato()
        {
            try
            {
                List<Metodo_de_pago> metodos = new MetodoDePagoNegocio().Listametodo()
                    .Where(m => !string.Equals(m.MetodoPago, IdsMetodoPago.NombreFiado, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                cboPagaCon.DisplayMember = "MetodoPago";
                cboPagaCon.ValueMember = "id";
                cboPagaCon.DataSource = metodos;

                int efectivo = metodos.FindIndex(m => string.Equals(m.MetodoPago, MetodoDePagoNegocio.MetodoEfectivo, StringComparison.OrdinalIgnoreCase));
                cboPagaCon.SelectedIndex = efectivo >= 0 ? efectivo : (metodos.Count > 0 ? 0 : -1);
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Error al cargar los métodos de pago del fiado");
                MessageBox.Show("No se pudieron cargar los métodos de pago: " + ex.Message);
            }
        }

        private void ConfigurarGrilla()
        {
            dgvSeLleva.Columns.Clear();

            var producto = new DataGridViewTextBoxColumn { Name = "colProducto", HeaderText = "PRODUCTO", ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable };
            var lleva = new DataGridViewTextBoxColumn { Name = "colLleva", HeaderText = "SE LLEVA", ReadOnly = true, Width = 95, SortMode = DataGridViewColumnSortMode.NotSortable };
            var precio = new DataGridViewTextBoxColumn { Name = "colPrecio", HeaderText = "PRECIO", ReadOnly = true, Width = 90, SortMode = DataGridViewColumnSortMode.NotSortable };
            var subtotal = new DataGridViewTextBoxColumn { Name = "colSubtotal", HeaderText = "SUBTOTAL", ReadOnly = true, Width = 100, SortMode = DataGridViewColumnSortMode.NotSortable };

            lleva.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            precio.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            precio.DefaultCellStyle.Format = "N2";
            subtotal.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            subtotal.DefaultCellStyle.Format = "N2";

            dgvSeLleva.Columns.AddRange(producto, lleva, precio, subtotal);

            foreach (LineaLlevada l in _lineas)
                dgvSeLleva.Rows.Add(l.Producto, l.Cantidad, l.Precio, l.Precio * l.Cantidad);
        }

        // Lee "PAGA AHORA". Vacío = 0 (se fía todo). Tiene que ser menor que el total: si paga todo, no hay nada que fiar.
        private bool TryLeerPagaAhora(out decimal paga, out string error)
        {
            paga = 0m;
            error = null;
            string texto = (txtPagaAhora.Text ?? string.Empty).Trim();
            if (texto.Length == 0)
                return true;

            if (!LectorNumerico.TryMontoOCero(texto, out paga))
            {
                error = "En \"PAGA AHORA\" va un importe (ej.: 1000 o 1000,50).";
                return false;
            }
            if (paga != Math.Round(paga, 2))
            {
                error = "El importe admite hasta 2 decimales.";
                return false;
            }
            if (paga >= montoActualCompra)
            {
                error = "Paga toda la compra: no hay nada para fiar. Volvé con Esc y cobrala como una venta común.";
                return false;
            }
            return true;
        }

        private void txtPagaAhora_TextChanged(object sender, EventArgs e)
        {
            ActualizarResumenDeCompra();
        }

        // Enter en "PAGA AHORA" fía (con el campo vacío, fía todo).
        private void txtPagaAhora_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                BtnFiar.PerformClick();
            }
        }

        // Debajo de la lista: el total, y lo que se le suma a la deuda (total - lo que paga ahora), calculado solo.
        private void ActualizarResumenDeCompra()
        {
            lblTotalCompra.Text = "TOTAL DE LA COMPRA: $ " + montoActualCompra.ToString("N2");

            decimal paga;
            string error;
            if (!TryLeerPagaAhora(out paga, out error))
            {
                lblSeLeSuma.Text = "SE LE SUMA A LA DEUDA: ----";
                lblAviso.Text = error;
                cboPagaCon.Visible = false;
                lblCon.Visible = false;
                return;
            }

            decimal seLeSuma = montoActualCompra - paga;
            string texto = "SE LE SUMA A LA DEUDA: $ " + seLeSuma.ToString("N2");
            if (_deudaActual.HasValue)
                texto += "     (queda debiendo $ " + (_deudaActual.Value + seLeSuma).ToString("N2") + ")";

            lblSeLeSuma.Text = texto;
            lblAviso.Text = string.Empty;

            // El método de pago solo tiene sentido si entrega algo ahora.
            cboPagaCon.Visible = paga > 0;
            lblCon.Visible = cboPagaCon.Visible;
        }

        private void CargarComboDeudores()
        {
            try
            {
                // 1. Configuramos el comportamiento primero
                cboNombreDeudor.ValueMember = "Id";
                cboNombreDeudor.DisplayMember = "Nombre";

                // 2. Asignamos los datos después
                cboNombreDeudor.DataSource = clienteNegocio.listarActivos();

                // 3. Limpiamos la selección inicial
                cboNombreDeudor.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString());
            }
        }

        private void cboNombreDeudor_SelectedIndexChanged(object sender, EventArgs e)
        {
            // -1: el combo está vacío o limpiándose. Al cargar la lista pasa un instante por el primer deudor antes de quedar
            // sin elegir: se olvida su deuda para no mostrar "queda debiendo" de alguien que no se eligió.
            if (cboNombreDeudor.SelectedIndex == -1)
            {
                _deudaActual = null;
                ActualizarResumenDeCompra();
                return;
            }

            try
            {
                Cliente seleccionado = (Cliente)cboNombreDeudor.SelectedItem;

                ClienteNegocio negocio = new ClienteNegocio();
                decimal deudaTotal = negocio.ObtenerDeudaActual(seleccionado.Id);
                _deudaActual = deudaTotal;
                lblDeuda.Text = deudaTotal.ToString("N2"); // "N2" para número con 2 decimales
                lblDeuda.Refresh();

                // Lógica de colores para el estado
                if (deudaTotal > 0)
                {
                    lblEstadoDeuda.Text = "DEUDA PENDIENTE";
                    lblEstadoDeuda.ForeColor = Color.Red;
                }
                else
                {
                    lblEstadoDeuda.Text = "PAGADA / SIN DEUDA";
                    lblEstadoDeuda.ForeColor = Color.Green;
                }

                ActualizarResumenDeCompra();

                // Lo siguiente es decir cuánto paga ahora (o Enter con el campo vacío para fiar todo).
                txtPagaAhora.Focus();
                txtPagaAhora.SelectAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString());
            }
        }

        private bool _guardando;

        private void BtnFiar_Click(object sender, EventArgs e)
        {
            if (_guardando)
                return;   // un doble clic / doble Enter no debe fiar dos veces

            if (cboNombreDeudor.SelectedItem == null)
            {
                MessageBox.Show("Debe seleccionar un deudor.");
                cboNombreDeudor.Focus();
                return;
            }

            decimal paga;
            string error;
            if (!TryLeerPagaAhora(out paga, out error))
            {
                MessageBox.Show(error);
                txtPagaAhora.Focus();
                txtPagaAhora.SelectAll();
                return;
            }

            // Lo que entrega ahora se registra como pago a cuenta, con el método elegido (así entra a la caja).
            PagoACuenta pagoACuenta = null;
            if (paga > 0)
            {
                Metodo_de_pago metodo = cboPagaCon.SelectedItem as Metodo_de_pago;
                if (metodo == null)
                {
                    MessageBox.Show("Elegí con qué método paga lo que entrega ahora.");
                    cboPagaCon.Focus();
                    return;
                }
                pagoACuenta = new PagoACuenta { IdMetodo = metodo.id, NombreMetodo = metodo.MetodoPago, Monto = paga };
            }

            _guardando = true;
            try
            {
                Cliente seleccionado = (Cliente)cboNombreDeudor.SelectedItem;
                decimal seLeSuma = montoActualCompra - paga;

                // Venta fiada, líneas, descuento de stock, detalle del deudor y pago a cuenta en UNA sola transacción:
                // si algo falla no queda ni la deuda, ni el pago, ni el stock a medias.
                new VentaNegocio().RegistrarVentaCompleta(
                    _listaArticulos,
                    IdsMetodoPago.Fiado,
                    _nombreMetodo,
                    _subtotalSinRecargo,
                    montoActualCompra,
                    seleccionado.Id,
                    pagoACuenta: pagoACuenta);

                if (pagoACuenta != null)
                    MessageBox.Show("¡Venta fiada registrada con éxito!" + Environment.NewLine +
                                    "Pagó $ " + paga.ToString("N2") + " con " + pagoACuenta.NombreMetodo +
                                    " y se le sumaron $ " + seLeSuma.ToString("N2") + " a la deuda.");
                else
                    MessageBox.Show("¡Venta fiada registrada con éxito!" + Environment.NewLine +
                                    "Se le sumaron $ " + seLeSuma.ToString("N2") + " a la deuda.");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Error al registrar el fiado");
                MessageBox.Show("No se pudo registrar el fiado. No se guardó nada (ni la deuda, ni el pago, ni el stock), podés reintentar." +
                                Environment.NewLine + Environment.NewLine + "Detalle: " + ex.Message);
            }
            finally
            {
                _guardando = false;
            }
        }

        private void btnNuevoDeudor_Click(object sender, EventArgs e)
        {
            // Abrimos tu nuevo formulario como una ventana de diálogo
            using (frmNuevoClientecs ventana = new frmNuevoClientecs())
            {
                ventana.ShowDialog();

                // Si el usuario hizo clic en AGREGAR
                if (ventana.DialogResult == DialogResult.OK)
                {
                    try
                    {
                        // Guardamos en la Base de Datos usando el método que ya hicimos
                        clienteNegocio.AgregarNuevo(ventana.NombreDeudor);

                        MessageBox.Show("¡Nuevo deudor guardado con éxito!");

                        // Recargamos el ComboBox para que aparezca el nuevo nombre
                        CargarComboDeudores();

                        // Lo seleccionamos automáticamente por comodidad
                        cboNombreDeudor.Text = ventana.NombreDeudor;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error al guardar: " + ex.Message);
                    }
                }
            }
        }

        private void FIADO_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (this.ContainsFocus) // Solo cierra si esta ventana tiene el foco activo
                {
                    this.Close();
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }
    }
}
