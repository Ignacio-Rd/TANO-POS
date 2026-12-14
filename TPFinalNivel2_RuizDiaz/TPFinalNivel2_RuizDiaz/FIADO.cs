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

        // Lo que el cliente se lleva, agrupado por producto, y cuántas unidades de cada uno quedan fiadas.
        // El resto se paga en el momento (ej.: se lleva una gaseosa y unas papas, paga la gaseosa y fía las papas).
        private class LineaLlevada
        {
            public int IdArticulo;
            public string Producto;
            public int Cantidad;
            public decimal Precio;
        }

        private List<LineaLlevada> _lineas = new List<LineaLlevada>();
        private int[] _aFiar = new int[0];

        public FIADO(decimal montoTotal, decimal subtotal, List<Articulos> lista, int idMetodo, string nombreMetodo, int idventa)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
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
                    IdArticulo = g.Key,
                    Producto = g.First().Nombre,
                    Cantidad = g.Count(),
                    Precio = g.First().Precio
                })
                .ToList();
            _aFiar = _lineas.Select(l => l.Cantidad).ToArray();   // por defecto se fía todo, como siempre

            ConfigurarGrilla();

            // Cargamos el monto de la compra actual en el TextBox para que ya aparezca
            txtSumaDeuda.Text = montoActualCompra.ToString("0.00");
            ActualizarResumenDeCompra();
        }

        private void FIADO_Load(object sender, EventArgs e)
        {
            this.KeyPreview = true; // ← AGREGÁ ESTO
            CargarComboDeudores();
            txtSumaDeuda.Text = montoActualCompra.ToString("0.00");
            lblEstadoDeuda.Text = "----";
            lblDeuda.Text = "----";
            CargarMetodosDePagoInmediato();
            ActualizarResumenDeCompra();
        }

        // Con qué puede pagar el cliente lo que no se fía (todos los métodos menos FIADO; arranca en Efectivo).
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

        // ¿Queda algo de lo que se lleva que NO se fía (o sea, que se paga ahora)?
        private bool HayUnidadesSinFiar()
        {
            return _lineas.Where((l, i) => _aFiar[i] < l.Cantidad).Any();
        }

        private void ConfigurarGrilla()
        {
            dgvSeLleva.Columns.Clear();

            var producto = new DataGridViewTextBoxColumn { Name = "colProducto", HeaderText = "PRODUCTO", ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable };
            var lleva = new DataGridViewTextBoxColumn { Name = "colLleva", HeaderText = "SE LLEVA", ReadOnly = true, Width = 80, SortMode = DataGridViewColumnSortMode.NotSortable };
            var precio = new DataGridViewTextBoxColumn { Name = "colPrecio", HeaderText = "PRECIO", ReadOnly = true, Width = 80, SortMode = DataGridViewColumnSortMode.NotSortable };
            var aFiar = new DataGridViewTextBoxColumn { Name = "colAFiar", HeaderText = "A FIAR", ReadOnly = false, Width = 70, SortMode = DataGridViewColumnSortMode.NotSortable };
            var fiado = new DataGridViewTextBoxColumn { Name = "colFiado", HeaderText = "FIADO", ReadOnly = true, Width = 90, SortMode = DataGridViewColumnSortMode.NotSortable };

            lleva.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            aFiar.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            aFiar.DefaultCellStyle.Font = new Font(dgvSeLleva.DefaultCellStyle.Font, FontStyle.Bold);
            precio.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            precio.DefaultCellStyle.Format = "N2";
            fiado.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            fiado.DefaultCellStyle.Format = "N2";

            dgvSeLleva.Columns.AddRange(producto, lleva, precio, aFiar, fiado);

            for (int i = 0; i < _lineas.Count; i++)
            {
                LineaLlevada l = _lineas[i];
                dgvSeLleva.Rows.Add(l.Producto, l.Cantidad, l.Precio, _aFiar[i], l.Precio * _aFiar[i]);
            }
        }

        // Cuando se cambia "A FIAR" de un producto: se valida, se recalcula lo fiado y "SE LE SUMA".
        // Un valor mal escrito no deja la grilla trabada: se corrige solo y se avisa debajo de la lista.
        private void dgvSeLleva_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _lineas.Count || dgvSeLleva.Columns[e.ColumnIndex].Name != "colAFiar")
                return;

            LineaLlevada linea = _lineas[e.RowIndex];
            DataGridViewRow fila = dgvSeLleva.Rows[e.RowIndex];
            string texto = Convert.ToString(fila.Cells["colAFiar"].Value) ?? string.Empty;

            if (!LectorNumerico.TryEntero(texto, out int unidades))
            {
                lblAviso.Text = "En \"A FIAR\" va un número entero (0 o más). Quedó en " + _aFiar[e.RowIndex] + ".";
            }
            else if (unidades > linea.Cantidad)
            {
                _aFiar[e.RowIndex] = linea.Cantidad;
                lblAviso.Text = "Se lleva " + linea.Cantidad + " de " + linea.Producto + ": no se pueden fiar más.";
            }
            else
            {
                _aFiar[e.RowIndex] = unidades;
                lblAviso.Text = string.Empty;
            }

            fila.Cells["colAFiar"].Value = _aFiar[e.RowIndex];
            fila.Cells["colFiado"].Value = linea.Precio * _aFiar[e.RowIndex];
            RecalcularMontoAFiar();
        }

        // "SE LE SUMA" = lo que quedó fiado (con el mismo recargo que tiene la compra). Si se fía todo, es el total de la compra tal cual.
        private void RecalcularMontoAFiar()
        {
            decimal totalLineas = _lineas.Sum(l => l.Precio * l.Cantidad);
            decimal fiadoLineas = _lineas.Select((l, i) => l.Precio * _aFiar[i]).Sum();

            decimal monto;
            if (_lineas.Select((l, i) => _aFiar[i] == l.Cantidad).All(x => x) || totalLineas <= 0)
                monto = montoActualCompra;
            else
                monto = Math.Round(fiadoLineas * (montoActualCompra / totalLineas), 2, MidpointRounding.AwayFromZero);

            txtSumaDeuda.Text = monto.ToString("0.00");
            ActualizarResumenDeCompra();
        }

        private void txtSumaDeuda_TextChanged(object sender, EventArgs e)
        {
            ActualizarResumenDeCompra();
        }

        // Debajo de la lista: cuánto es la compra y cuánto paga ahora (lo que no se fía).
        private void ActualizarResumenDeCompra()
        {
            lblTotalCompra.Text = "TOTAL DE LA COMPRA: $ " + montoActualCompra.ToString("N2");

            if (LectorNumerico.TryMontoOCero(txtSumaDeuda.Text, out decimal aFiar))
                lblPagaAhora.Text = "PAGA AHORA: $ " + Math.Max(0m, montoActualCompra - aFiar).ToString("N2") + (HayUnidadesSinFiar() ? "  CON" : "");
            else
                lblPagaAhora.Text = "PAGA AHORA: ----";

            // El método de pago solo tiene sentido si queda algo que se paga en el momento.
            cboPagaCon.Visible = HayUnidadesSinFiar();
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
            // Si el SelectedIndex es -1, el combo está vacío o limpiándose, no hacemos nada
            if (cboNombreDeudor.SelectedIndex == -1) return;

            try
            {
                Cliente seleccionado = (Cliente)cboNombreDeudor.SelectedItem;

                

                ClienteNegocio negocio = new ClienteNegocio();
                decimal deudaTotal = negocio.ObtenerDeudaActual(seleccionado.Id);
                lblDeuda.Text = deudaTotal.ToString("N2"); // "N2" para número con 2 decimales
                lblDeuda.Refresh(); // <--- AGREGÁ ESTA LÍNEA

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

                BtnFiar.Focus();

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
                return;
            }
            _guardando = true;
            try
            {
                VentaNegocio negocio = new VentaNegocio();
                Cliente seleccionado = (Cliente)cboNombreDeudor.SelectedItem;

                if (!LectorNumerico.TryMonto(txtSumaDeuda.Text, out decimal montoAFiar))
                {
                    MessageBox.Show("Por favor, ingrese un monto válido mayor a 0.");
                    return;
                }

                if (_lineas.Count > 0 && _aFiar.Sum() == 0)
                {
                    MessageBox.Show("No hay ningún producto para fiar: poné en \"A FIAR\" cuántas unidades quedan en la cuenta.");
                    dgvSeLleva.Focus();
                    return;
                }

                // Qué unidades quedan a nombre del deudor (lo demás lo paga en el momento).
                Dictionary<int, int> cantidadesAFiar = null;
                if (_lineas.Count > 0)
                {
                    cantidadesAFiar = new Dictionary<int, int>();
                    for (int i = 0; i < _lineas.Count; i++)
                        cantidadesAFiar[_lineas[i].IdArticulo] = _aFiar[i];
                }

                // Lo que el cliente paga en el momento (lo que no se fía) se registra como una venta aparte,
                // con el método que se eligió: así esa plata entra a la caja y a los informes.
                PagoInmediato pagoInmediato = null;
                decimal subtotalFiado = _subtotalSinRecargo;
                if (_lineas.Count > 0 && HayUnidadesSinFiar())
                {
                    Metodo_de_pago metodo = cboPagaCon.SelectedItem as Metodo_de_pago;
                    if (metodo == null)
                    {
                        MessageBox.Show("Elegí con qué método paga lo que no se fía.");
                        cboPagaCon.Focus();
                        return;
                    }

                    decimal subtotalPagado = _lineas.Select((l, i) => l.Precio * (l.Cantidad - _aFiar[i])).Sum();
                    subtotalFiado = Math.Max(0m, _subtotalSinRecargo - subtotalPagado);
                    pagoInmediato = new PagoInmediato
                    {
                        IdMetodo = metodo.id,
                        NombreMetodo = metodo.MetodoPago,
                        SubtotalSinRecargo = subtotalPagado,
                        Total = Math.Max(0m, montoActualCompra - montoAFiar)
                    };
                }

                // Venta, líneas, descuento de stock y detalle del deudor en UNA sola transacción:
                // si algo falla no queda ni la deuda ni el stock a medias.
                negocio.RegistrarVentaCompleta(
                    _listaArticulos,
                    IdsMetodoPago.Fiado,
                    _nombreMetodo,
                    subtotalFiado,
                    montoAFiar,
                    seleccionado.Id,
                    cantidadesAFiar,
                    pagoInmediato);

                if (pagoInmediato != null)
                    MessageBox.Show("¡Venta fiada registrada con éxito!" + Environment.NewLine +
                                    "Quedaron fiados $ " + montoAFiar.ToString("N2") + " y se cobraron $ " +
                                    pagoInmediato.Total.ToString("N2") + " con " + pagoInmediato.NombreMetodo + ".");
                else
                    MessageBox.Show($"¡Venta fiada registrada con éxito!");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Error al registrar el fiado");
                MessageBox.Show("No se pudo registrar el fiado. No se guardó nada (ni la deuda ni el stock), podés reintentar." +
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

        // Enter en la celda "A FIAR" confirma lo escrito y recalcula (antes la celda quedaba en edición y los importes sin actualizar,
        // y hacía falta Tab). Si no se está editando, Enter queda como estaba.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter && dgvSeLleva.ContainsFocus && dgvSeLleva.IsCurrentCellInEditMode)
            {
                dgvSeLleva.EndEdit();   // dispara CellEndEdit, que valida y recalcula
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void FIADO_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (this.ContainsFocus) // ← Solo cierra si TOTAL_A_COBRAR tiene el foco activo
                {
                    this.Close();
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }
        


        }
    }


