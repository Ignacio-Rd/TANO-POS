using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Dominio;
using Negocios;
using Negocio_;

namespace TPFinalNivel2_RuizDiaz
{
    public partial class Venta_Por_Venta : Form
    {
        private List<Ventas> listaventas = new List<Ventas>();

        private List<TotalPorFecha> listafechas = new List<TotalPorFecha>();

        

        private Ventas ventas = null;


        public Venta_Por_Venta()
        {
            InitializeComponent();
            AgregarBotonVerEliminadas();
            Diseno.Estilizador.Aplicar(this);
            CrearPanelDesglose();
            CrearPanelCobro();
            CrearResumenFiado();
            AcomodarPantalla();   // VENTAS.Diseno.cs: se adapta al tamaño de la ventana (entra en 1366x768)
            DgvVentas.DataBindingComplete += (s, e) => PintarFilasPorTipo();

            // Configuración DtpInicio
            DtpHoraInicio.Format = DateTimePickerFormat.Custom;
            DtpHoraInicio.CustomFormat = "HH:mm"; // <--- AGREGAMOS :mm PARA LOS MINUTOS
            DtpHoraInicio.ShowUpDown = true;

            // Configuración DtpFin
            DtpHoraFin.Format = DateTimePickerFormat.Custom;
            DtpHoraFin.CustomFormat = "HH:mm";    // <--- AGREGAMOS :mm PARA LOS MINUTOS
            DtpHoraFin.ShowUpDown = true;

            DtpHoraInicio.Value = DateTime.Today;

            // Hora Fin: Hoy a las 23:59
            DtpHoraFin.Value = DateTime.Today.AddHours(23).AddMinutes(59);

        }

        // Acceso al registro de ventas eliminadas (quién, cuándo y por qué). Se arma por código, debajo de la columna de botones de la derecha.
        private void AgregarBotonVerEliminadas()
        {
            var boton = new Button
            {
                Name = "BtnVerEliminadas",
                Text = "VER ELIMINADAS",
                Size = button1.Size,
                Font = button1.Font,
                TabIndex = 90
            };
            boton.Location = new Point(button1.Left, button1.Bottom + (button1.Top - BtnFrmFiados.Bottom));
            boton.Click += BtnVerEliminadas_Click;
            Controls.Add(boton);
            _btnVerEliminadas = boton;
        }

        private void cargar()
        {
            VentaNegocio negocio = new VentaNegocio();
            listaventas = negocio.Listar_ventas();
            DgvVentas.DataSource = listaventas;
            OcultarColumnas();

        }

        private void cargarVolver()
        {
            VentaNegocio negocio = new VentaNegocio();

            listaventas = negocio.Listar_ventas();

            DgvVentas.DataSource = listaventas;
            OcultarColumnas();
        }

        private void CargarGrillaFiltrada(List<Ventas> lista)
        {
            // Ya no le pedimos nada al 'negocio' aquí adentro.
            // Solo usamos la lista que nos llegó por el paréntesis.
            DgvVentas.DataSource = lista;
            OcultarColumnas();

            if (lista.Count == 0)
            {
                MessageBox.Show("No hay ventas en la fecha seleccionada.");
            }

            CalcularTotal(lista);
        }


        private void cargarFechaTotal (List<TotalPorFecha> totalPorFechas, DateTime fecha)
        {
            TtotalPorFechNegocio negocio = new TtotalPorFechNegocio();

            totalPorFechas = negocio.TotalPorFechas(fecha);

          //  DgvTotalDia.DataSource = totalPorFechas;


        }

        private void VENTAS_Load(object sender, EventArgs e)
        {
            cargar();
        }

        // Último filtro aplicado (por fecha o por rango horario), para repetirlo igual después de eliminar una venta:
        // así los totales de la izquierda y la lista no quedan desactualizados. null = se está viendo todo.
        private Action _ultimoFiltro;

        private void BtnFiltrarFecha_Click(object sender, EventArgs e)
        {
            DateTime fechaseleccionada = DtpFiltro.Value.Date;
            FiltrarPorFecha(fechaseleccionada);
            _ultimoFiltro = () => FiltrarPorFecha(fechaseleccionada);
        }

        private void FiltrarPorFecha(DateTime fechaseleccionada)
        {
            VentaNegocio negocio = new VentaNegocio();

            // 1. Obtenemos la lista una sola vez
            List<Ventas> listafecha = negocio.FiltrarFecha(fechaseleccionada);

            // 2. La asignamos directamente o usamos el método de carga corregido
            CargarGrillaFiltrada(listafecha);

            ActualizarInterfaz(listafecha);
        }

        private void BtnFiltrarTotal_Click(object sender, EventArgs e)
        {
            DateTime fechaseleccionada = DtpFiltro.Value.Date;

            TtotalPorFechNegocio negocio = new TtotalPorFechNegocio();

            List<TotalPorFecha> totalPorFechas = negocio.TotalPorFechas(fechaseleccionada);

          

        }

        private void BtnVolverVenta_Click(object sender, EventArgs e)
        {
            VentaNegocio negocio = new VentaNegocio();

            listaventas = negocio.Listar_ventas();


            DgvVentas.DataSource = listaventas;

            DGVVentas_Agrupadas.DataSource = null;
            DGVVentas_Agrupadas.Columns.Clear();
            MostrarDetalleDeVenta();
            MostrarDesglose(null);
            lblRecaudacionTotal.Text = "---";
            _ultimoFiltro = null;

            OcultarColumnas();

            

        }

        private void BtnVolverFecha_Click(object sender, EventArgs e)
        {

            TtotalPorFechNegocio negocio = new TtotalPorFechNegocio();

            listafechas = negocio.listarFecha();

            

            DgvVentas.DataSource = listafechas;

            OcultarColumnas();

        }

        private void BtnBorrarVenta_Click(object sender, EventArgs e)
        {
            // 1. Verificamos que haya una fila seleccionada y que sea una venta
            Ventas seleccionado = DgvVentas.CurrentRow == null ? null : DgvVentas.CurrentRow.DataBoundItem as Ventas;

            if (seleccionado == null)
            {
                MessageBox.Show("Por favor, seleccione una venta de la lista para eliminar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Las listas por fecha también muestran cobros de deudores: son otra tabla y NO se borran como ventas.
            if (seleccionado.EsCobroDeuda)
            {
                MessageBox.Show("Esta fila es un cobro de deudor, no una venta. Los cobros se anulan desde la pantalla de deudores.",
                                "No se puede eliminar", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 2. Pedimos el motivo (obligatorio): queda registrado junto con el usuario y la fecha.
            string metodo = seleccionado.metododepago != null ? seleccionado.metododepago.MetodoPago : "";
            string resumen = "Venta Nº " + seleccionado.Id + "  ·  " + seleccionado.Fecha.ToString("dd/MM/yyyy HH:mm") +
                             "  ·  " + seleccionado.Total.ToString("C2") + "  ·  " + metodo;

            // Si al fiarla el cliente entregó algo ("PAGA AHORA"), ese pago se anula junto con la venta: se avisa antes.
            string avisoEntregado = null;
            if (seleccionado.EsFiado)
            {
                try
                {
                    DetalleVentaFiada fiada = new VentaNegocio().ObtenerDetalleVentaFiada(seleccionado.Id);
                    if (fiada != null && fiada.PagoEnElMomento > 0)
                        avisoEntregado = "Al fiarla entregó " + fiada.PagoEnElMomento.ToString("C2") + " con " + fiada.MetodoPagoEnElMomento +
                                         ": ese pago también se anula y hay que devolvérselo al cliente.";
                }
                catch (Exception ex)
                {
                    RegistroErrores.Registrar(ex, "Ver lo entregado al fiar la venta " + seleccionado.Id);
                }
            }

            using (var pedido = new Auditoria.PedirMotivoEliminacion(resumen, avisoEntregado))
            {
                if (pedido.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    // 3. Una sola transacción: constancia + devolución de stock + lo entregado al fiar + borrado
                    ResultadoEliminacion resultado = new VentaNegocio().EliminarVentaConAuditoria(seleccionado.Id, pedido.Motivo, pedido.Responsable);

                    string mensaje = "Venta eliminada. Se devolvieron " + resultado.UnidadesRepuestas + " unidad(es) al stock y quedó registrada la eliminación.";
                    if (resultado.EntregadoAlFiarAnulado > 0)
                        mensaje += Environment.NewLine + Environment.NewLine +
                                   "También se anuló lo que entregó al fiarla: " + resultado.EntregadoAlFiarAnulado.ToString("C2") +
                                   " con " + resultado.MediosEntregadoAlFiar + ". Devolvéselo al cliente.";
                    MessageBox.Show(mensaje, "Listo", MessageBoxButtons.OK, MessageBoxIcon.Information);

                    // 4. Refrescamos la grilla y los totales, repitiendo el filtro que se estaba mirando
                    if (_ultimoFiltro != null)
                        _ultimoFiltro();
                    else
                        cargar();
                }
                catch (Exception ex)
                {
                    RegistroErrores.Registrar(ex, "Eliminar venta " + seleccionado.Id);
                    MessageBox.Show("No se pudo eliminar. No se cambió nada." + Environment.NewLine + Environment.NewLine + ex.Message,
                                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnVerEliminadas_Click(object sender, EventArgs e)
        {
            using (var registro = new Auditoria.VentasEliminadasForm())
                registro.ShowDialog(this);
        }

        private void FiltroRango_Click(object sender, EventArgs e)
        {
            int anio = DtpFiltro.Value.Year;
            int mes = DtpFiltro.Value.Month;
            int dia = DtpFiltro.Value.Day;

            if (DtpHoraInicio.Value.TimeOfDay > DtpHoraFin.Value.TimeOfDay)
            {
                MessageBox.Show("La hora de inicio no puede ser mayor a la hora de fin.", "Rango Horario Inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DateTime HoraInicio = new DateTime(anio, mes, dia, DtpHoraInicio.Value.Hour, DtpHoraInicio.Value.Minute, 0);
            DateTime HoraFin = new DateTime(anio, mes, dia, DtpHoraFin.Value.Hour, DtpHoraFin.Value.Minute, 59);

            FiltrarPorRango(HoraInicio, HoraFin);
            _ultimoFiltro = () => FiltrarPorRango(HoraInicio, HoraFin);
        }

        private void FiltrarPorRango(DateTime HoraInicio, DateTime HoraFin)
        {
            VentaNegocio negocio = new VentaNegocio();
            decimal deudaHistorica; // Variable para recibir el valor out

            try
            {
                // Llamamos al nuevo método con el parámetro out
                List<Ventas> listaRango = negocio.ConsultaRango(HoraInicio, HoraFin, out deudaHistorica);

                DgvVentas.DataSource = null;
                DgvVentas.DataSource = listaRango;
                OcultarColumnas();

                if (listaRango.Count == 0)
                {
                    MessageBox.Show($"No se hallaron ventas entre las {HoraInicio:HH:mm} y las {HoraFin:HH:mm}.");
                }

                // Llamamos a tu interfaz enviándole la lista y la deuda calculada
                ActualizarInterfaz(listaRango);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }
        }

        public void OcultarColumnas()
        {
            DgvVentas.Columns["Id"].Visible = false;
            DgvVentas.Columns["id_metodo"].Visible = false;
            DgvVentas.Columns["IdCliente"].Visible = false;

            // Qué es cada fila y de quién, al lado de la fecha: Fecha · Tipo · Cliente · Medio de pago · Total.
            string[] orden = { "Fecha", "Tipo", "Cliente", "metododepago", "Total" };
            int posicion = 0;
            foreach (string nombre in orden)
                if (DgvVentas.Columns.Contains(nombre))
                    DgvVentas.Columns[nombre].DisplayIndex = posicion++;

            // "Cobro de deuda" entero (si no, se corta en "Cobro de ...").
            if (DgvVentas.Columns.Contains("Tipo"))
                DgvVentas.Columns["Tipo"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;

            // Fecha con la hora, sin segundos y sin cortarse ("16/12/2026 21:34"; antes quedaba "16/12/2026 2...").
            if (DgvVentas.Columns.Contains("Fecha"))
            {
                DgvVentas.Columns["Fecha"].DefaultCellStyle.Format = "dd/MM/yyyy HH:mm";
                DgvVentas.Columns["Fecha"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            }

            // Con la fecha completa, "metododepago" ya no entra: "Medio" (de pago). Las columnas que reparten el resto del
            // ancho le dejan más lugar al medio, para que "Mercado Pago" se lea entero.
            // El total toma el ancho de sus números (nunca se corta) y Cliente y Medio se reparten el resto.
            if (DgvVentas.Columns.Contains("metododepago"))
            {
                DgvVentas.Columns["metododepago"].HeaderText = "Medio";
                DgvVentas.Columns["metododepago"].FillWeight = 160;
            }
            if (DgvVentas.Columns.Contains("Cliente"))
                DgvVentas.Columns["Cliente"].FillWeight = 100;
            if (DgvVentas.Columns.Contains("Total"))
                DgvVentas.Columns["Total"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
        }

        // Colores suaves por tipo, para distinguir de un vistazo los cobros de deuda y los fiados de las ventas comunes.
        private static readonly Color FondoCobroDeuda = Color.FromArgb(226, 244, 230);
        private static readonly Color FondoVentaFiada = Color.FromArgb(255, 243, 214);

        private void PintarFilasPorTipo()
        {
            foreach (DataGridViewRow fila in DgvVentas.Rows)
            {
                var venta = fila.DataBoundItem as Ventas;
                if (venta == null)
                    continue;

                if (venta.EsCobroDeuda)
                    fila.DefaultCellStyle.BackColor = FondoCobroDeuda;
                else if (venta.EsFiado)
                    fila.DefaultCellStyle.BackColor = FondoVentaFiada;
            }
        }

        // ---------- Detalle de un cobro de deuda ----------
        // Un cobro no tiene productos: en lugar de la lista se muestra quién pagó, cuánto, con qué y cómo le quedó la cuenta.

        private Panel _panelCobro;
        private TableLayoutPanel _tablaCobro;
        private Label _notaCobro;
        private const string TituloDetalleVenta = "(DETALLE DE LA VENTA)";
        private const string TituloDetalleCobro = "(DETALLE DEL COBRO DE DEUDA)";
        private const string TituloDetalleEntregadoAlFiar = "(DETALLE DE LO ENTREGADO AL FIAR)";

        private void CrearPanelCobro()
        {
            _panelCobro = new Panel
            {
                Name = "PanelDetalleCobro",
                Location = DGVVentas_Agrupadas.Location,
                Size = DGVVentas_Agrupadas.Size,
                Anchor = DGVVentas_Agrupadas.Anchor,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(16, 8, 16, 4),
                Visible = false
            };

            _tablaCobro = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                BackColor = Color.White
            };
            _tablaCobro.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _tablaCobro.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _notaCobro = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 36,
                Font = Diseno.Tema.Fuente(10f),
                ForeColor = Diseno.Tema.TextoSuave,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft
            };

            // Dock=Top: el último agregado queda arriba.
            _panelCobro.Controls.Add(_notaCobro);
            _panelCobro.Controls.Add(_tablaCobro);
            Controls.Add(_panelCobro);
            _panelCobro.BringToFront();
            _panelCobro.Resize += (s, e) => AjustarNotaCobro();
        }

        // La nota toma el alto de su texto (en una ventana angosta ocupa dos o tres renglones).
        private void AjustarNotaCobro()
        {
            int ancho = Math.Max(100, _panelCobro.ClientSize.Width - _panelCobro.Padding.Horizontal);
            _notaCobro.Height = TextRenderer.MeasureText(_notaCobro.Text ?? string.Empty, _notaCobro.Font, new Size(ancho, 0), TextFormatFlags.WordBreak).Height + 10;
        }

        private void AgregarRenglonCobro(string concepto, string valor, bool destacado = false)
        {
            int fila = _tablaCobro.RowCount++;
            _tablaCobro.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _tablaCobro.Controls.Add(new Label
            {
                Text = concepto,
                AutoSize = true,
                Font = Diseno.Tema.Fuente(10.5f),
                ForeColor = Diseno.Tema.TextoSuave,
                Margin = new Padding(0, 1, 24, 1)
            }, 0, fila);
            _tablaCobro.Controls.Add(new Label
            {
                Text = valor,
                AutoSize = true,
                Font = Diseno.Tema.Fuente(10.5f, destacado),
                ForeColor = Diseno.Tema.Texto,
                Margin = new Padding(0, 1, 0, 1)
            }, 1, fila);
        }

        private void MostrarDetalleCobro(Ventas cobro)
        {
            DetalleCobroDeuda d = new VentaNegocio().ObtenerDetalleCobro(cobro.Id);

            _tablaCobro.SuspendLayout();
            foreach (Control c in _tablaCobro.Controls.Cast<Control>().ToList())
            {
                _tablaCobro.Controls.Remove(c);
                c.Dispose();
            }
            _tablaCobro.RowStyles.Clear();
            _tablaCobro.RowCount = 0;

            if (d == null)
            {
                AgregarRenglonCobro("Cobro de deuda", "no se encontró (¿se anuló?)");
                _notaCobro.Text = string.Empty;
            }
            else
            {
                AgregarRenglonCobro("Cliente", d.Cliente, true);
                AgregarRenglonCobro("Fecha", d.Fecha.ToString("dd/MM/yyyy HH:mm"));
                AgregarRenglonCobro("Pagó", d.Monto.ToString("C2") + "  con " + d.MetodoPago, true);
                AgregarRenglonCobro("Debía antes", d.DeudaAntes.ToString("C2"));
                AgregarRenglonCobro(d.DeudaDespues < 0 ? "Le quedó a favor" : "Le quedó debiendo",
                                    Math.Abs(d.DeudaDespues).ToString("C2"), true);

                _notaCobro.Text = d.IdVentaFiada.HasValue
                    ? "Lo entregó al fiar la venta N.º " + d.IdVentaFiada.Value + ". Es la misma plata del detalle de esa venta: no se suma dos veces."
                    : "Pago de deuda: no es una venta, por eso no tiene productos.";
            }
            _tablaCobro.ResumeLayout(true);

            OcultarResumenFiado();
            DGVVentas_Agrupadas.Visible = false;
            _panelCobro.Visible = true;
            _panelCobro.BringToFront();
            AjustarNotaCobro();
            label6.Text = d != null && d.IdVentaFiada.HasValue ? TituloDetalleEntregadoAlFiar : TituloDetalleCobro;
        }

        private void MostrarDetalleDeVenta()
        {
            _panelCobro.Visible = false;
            OcultarResumenFiado();
            DGVVentas_Agrupadas.Visible = true;
            label6.Text = TituloDetalleVenta;
        }

        // ---------- Resumen de una venta fiada ----------
        // Arriba de los productos, una franja (del mismo color que la fila) que dice si fió toda la compra o si pagó una
        // parte en el momento, y cómo le quedó la cuenta. La lista de productos se corre hacia abajo lo que ocupe la franja.

        private const string TituloDetalleFiado = "(DETALLE DE LA VENTA FIADA)";
        private Panel _resumenFiado;
        private Label _lblVeredictoFiado;
        private Label _lblQuePagoFiado;
        private Label _lblCuentaFiado;
        private const int MargenResumen = 8;

        private void CrearResumenFiado()
        {
            _resumenFiado = new Panel
            {
                Name = "PanelResumenFiado",
                Location = DGVVentas_Agrupadas.Location,
                Width = DGVVentas_Agrupadas.Width,
                BackColor = FondoVentaFiada,
                Visible = false
            };
            _resumenFiado.Resize += (s, e) => AjustarResumenFiado();
            _lblVeredictoFiado = new Label { AutoSize = false, Font = Diseno.Tema.Fuente(11f, true), ForeColor = Diseno.Tema.Texto, BackColor = Color.Transparent };
            _lblQuePagoFiado = new Label { AutoSize = false, Font = Diseno.Tema.Fuente(10f), ForeColor = Diseno.Tema.Texto, BackColor = Color.Transparent };
            _lblCuentaFiado = new Label { AutoSize = false, Font = Diseno.Tema.Fuente(10f), ForeColor = Diseno.Tema.Texto, BackColor = Color.Transparent };
            _resumenFiado.Controls.Add(_lblVeredictoFiado);
            _resumenFiado.Controls.Add(_lblQuePagoFiado);
            _resumenFiado.Controls.Add(_lblCuentaFiado);
            Controls.Add(_resumenFiado);
        }

        // La franja está acoplada arriba del detalle (VENTAS.Diseno.cs): la lista de productos ocupa solo lo que queda.
        private void MostrarResumenFiado(DetalleVentaFiada d)
        {
            _lblVeredictoFiado.Text = d.Veredicto;
            _lblQuePagoFiado.Text = d.QuePago;
            _lblCuentaFiado.Text = d.Cuenta;

            _resumenFiado.Visible = true;
            AjustarResumenFiado();
            label6.Text = TituloDetalleFiado;
        }

        // Alto según el texto y el ancho actual (puede ocupar más renglones en una ventana angosta o con un medio largo).
        private void AjustarResumenFiado()
        {
            if (_resumenFiado == null || !_resumenFiado.Visible)
                return;

            int ancho = Math.Max(100, _resumenFiado.ClientSize.Width - 2 * MargenResumen);
            int y = MargenResumen;
            foreach (Label l in new[] { _lblVeredictoFiado, _lblQuePagoFiado, _lblCuentaFiado })
            {
                Size medida = TextRenderer.MeasureText(l.Text, l.Font, new Size(ancho, 0), TextFormatFlags.WordBreak);
                l.Bounds = new Rectangle(MargenResumen, y, ancho, medida.Height + 2);
                y += medida.Height + 2;
            }
            int alto = y + MargenResumen - 2;
            if (_resumenFiado.Height != alto)
                _resumenFiado.Height = alto;
        }

        private void OcultarResumenFiado()
        {
            if (_resumenFiado != null)
                _resumenFiado.Visible = false;
        }

        public void OcultarColumnasDgvAgrup()
        {
            DGVVentas_Agrupadas.Columns["Id"].Visible = false;
            DGVVentas_Agrupadas.Columns["IdVenta"].Visible = false;
            DGVVentas_Agrupadas.Columns["Fecha"].Visible = false;
            // Con el detalle al lado de la lista, "PrecioUnitario" se cortaba: "Precio" entra entero.
            if (DGVVentas_Agrupadas.Columns.Contains("PrecioUnitario"))
                DGVVentas_Agrupadas.Columns["PrecioUnitario"].HeaderText = "Precio";
        }

        private void DtpHoraInicio_ValueChanged(object sender, EventArgs e)
        {

        }

        private void DgvVentas_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

      

        private void Buscar_Articulo_Click(object sender, EventArgs e)
        {
            CUANTO_SE_VENDIÓ_POR_PRODUCTO formulario = new CUANTO_SE_VENDIÓ_POR_PRODUCTO();
            formulario.ShowDialog();
        }

        private void TotalDía_Click(object sender, EventArgs e)
        {
            VentaTotalDia ventadia = new VentaTotalDia();

            ventadia.Show();
        }

        private void CalcularTotal(List<Ventas> lista)
        {
            // Usamos LINQ para sumar la propiedad .Total de cada objeto en la lista
            decimal totalSumado = lista.Sum(x => x.Total);

            // Lo mostramos en el Label con formato de moneda
            
            lblRecaudacionTotal.Text = $"Total Recaudado: {totalSumado.ToString("C")}";

            // Opcional: Cambiar el color si es 0
            
           
        }

        private void ActualizarInterfaz(List<Ventas> lista)
        {
            // El desglose se arma solo con los métodos que aparezcan en las ventas (cualquier método, nuevo o renombrado).
            MostrarDesglose(lista);

            // Lo realmente cobrado: todo menos el fiado.
            // (en un pago mixto cada parte cuenta con su medio: no hay una venta "mitad fiada")
            decimal totalRealEntrante = lista
                .SelectMany(PartesDeLaVenta)
                .Where(p => p.Key != MetodoFiado)
                .Sum(p => p.Value);

            lblRecaudacionTotal.Text = totalRealEntrante.ToString("C2");
            lblRecaudacionTotal.ForeColor = totalRealEntrante > 0 ? Color.DarkGreen : Color.DarkRed;
        }

        private const string MetodoFiado = Ventas.MedioFiado;

        // Panel donde se listan los totales por método de pago (ocupa el lugar de las etiquetas fijas de antes).
        private FlowLayoutPanel _panelDesglose;

        private void CrearPanelDesglose()
        {
            _panelDesglose = new FlowLayoutPanel
            {
                Name = "PanelDesglose",
                Location = new Point(26, 11),
                Size = new Size(320, 425),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true
            };
            Controls.Add(_panelDesglose);
            MostrarDesglose(null);
        }

        // Lo que cada fila aportó a cada medio de pago (ver Ventas.ImportesPorMedio: del fiado se descuenta lo que el
        // cliente entregó al fiar, que ya figura en su medio por la fila del cobro).
        private static IEnumerable<KeyValuePair<string, decimal>> PartesDeLaVenta(Ventas venta)
        {
            return venta.ImportesPorMedio();
        }

        // Agrupa las ventas por método de pago y muestra "Nombre =" con su total debajo. El fiado va al final.
        private void MostrarDesglose(List<Ventas> lista)
        {
            if (_panelDesglose == null)
                return;

            _panelDesglose.SuspendLayout();
            foreach (Control c in _panelDesglose.Controls.Cast<Control>().ToList())
            {
                _panelDesglose.Controls.Remove(c);
                c.Dispose();
            }

            // Una franja: cada medio es un bloque con su nombre arriba y el total abajo, uno al lado del otro
            // (si no entran todos en una fila, siguen en la de abajo).
            Font fuente = Diseno.Tema.Fuente(11f);
            Font fuenteTotal = Diseno.Tema.Fuente(12f, true);

            if (lista == null || lista.Count == 0)
            {
                string aviso = lista == null
                    ? "Total por método de pago: elegí una fecha y apretá FILTRAR."
                    : "Sin ventas en este período.";
                _panelDesglose.Controls.Add(new Label { AutoSize = true, Font = fuente, Text = aviso, Margin = new Padding(0, 4, 0, 0) });
            }
            else
            {
                var porMetodo = lista
                    .SelectMany(PartesDeLaVenta)
                    .GroupBy(p => p.Key)
                    .Select(g => new { Metodo = g.Key, Total = g.Sum(p => p.Value) })
                    .OrderBy(x => x.Metodo == MetodoFiado)
                    .ThenBy(x => x.Metodo);

                foreach (var m in porMetodo)
                {
                    string titulo = m.Metodo == MetodoFiado ? "Fiado" : m.Metodo;

                    var bloque = new FlowLayoutPanel
                    {
                        FlowDirection = FlowDirection.TopDown,
                        WrapContents = false,
                        AutoSize = true,
                        AutoSizeMode = AutoSizeMode.GrowAndShrink,
                        Padding = new Padding(0),
                        Margin = new Padding(0, 0, 28, 4)
                    };
                    bloque.Controls.Add(new Label
                    {
                        AutoSize = true,
                        Font = fuente,
                        Margin = new Padding(0),
                        Text = titulo + " ="
                    });
                    bloque.Controls.Add(new Label
                    {
                        AutoSize = true,
                        Font = fuenteTotal,
                        Margin = new Padding(0),
                        Text = m.Total.ToString("C2"),
                        ForeColor = m.Total > 0 ? Color.DarkGreen : Color.DarkRed
                    });
                    _panelDesglose.Controls.Add(bloque);
                }
            }

            _panelDesglose.ResumeLayout();
            AcomodarFilas();
        }

        private void BtnFrmFiados_Click(object sender, EventArgs e)
        {
            ListaDeudores formulario = new ListaDeudores();
            formulario.ShowDialog();
            cargarVolver();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            FechaInformeDeVentas formulario = new FechaInformeDeVentas();

            formulario.Show();
        }

        private void groupBox1_Enter(object sender, EventArgs e)
        {

        }

        private static IEnumerable<Venta_Por_Producto> FilasDePago(Ventas venta)
        {
            foreach (PagoVenta pago in venta.Pagos.OrderBy(p => p.Orden))
            {
                yield return new Venta_Por_Producto
                {
                    IdVenta = venta.Id,
                    Fecha = venta.Fecha,
                    Producto = "PAGO · " + pago.Descripcion,
                    Cantidad = 0,
                    PrecioUnitario = pago.MontoBase,
                    Recargo = pago.Recargo,
                    ImporteLinea = pago.Total
                };
            }
        }

        private void DgvVentas_SelectionChanged(object sender, EventArgs e)
        {

            if (DgvVentas.CurrentRow == null) return;
            if (DgvVentas.CurrentRow.Index < 0) return;

            try
            {
                Ventas seleccionada = DgvVentas.CurrentRow.DataBoundItem as Ventas;

                // Un cobro de deuda NO es una venta: su número es de otra tabla. Antes se buscaba como venta y aparecía
                // vacío o, peor, con los productos de la venta que tuviera el mismo número.
                if (seleccionada != null && seleccionada.EsCobroDeuda)
                {
                    MostrarDetalleCobro(seleccionada);
                    return;
                }

                MostrarDetalleDeVenta();
                Venta_Por_Producto_Negocio negocio = new Venta_Por_Producto_Negocio();
                int IdSeleccionado = Convert.ToInt32(DgvVentas.CurrentRow.Cells["Id"].Value);
                List<Venta_Por_Producto> detalle = negocio.ObtenerDetallePorId(IdSeleccionado);

                // Una venta pagada con varios medios lista, debajo de los productos, cada parte del pago con su propio recargo.
                // (Las filas de pago no son productos: llevan "PAGO ·" en el nombre y cantidad 0.)
                if (seleccionada != null && seleccionada.EsPagoMixto)
                    detalle.AddRange(FilasDePago(seleccionada));

                DGVVentas_Agrupadas.DataSource = detalle;
                OcultarColumnasDgvAgrup();

                // Venta fiada: además de los productos, si fió toda la compra o pagó una parte en el momento.
                if (seleccionada != null && seleccionada.EsFiado)
                {
                    DetalleVentaFiada fiado = new VentaNegocio().ObtenerDetalleVentaFiada(seleccionada.Id);
                    if (fiado != null)
                        MostrarResumenFiado(fiado);
                }
            }
            catch (Exception ex)
            {
                // Antes se tragaba el error en silencio y el detalle quedaba vacío sin explicación.
                RegistroErrores.Registrar(ex, "Detalle del historial de ventas");
            }
        }
    }
}
