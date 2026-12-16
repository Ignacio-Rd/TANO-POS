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

            using (var pedido = new Auditoria.PedirMotivoEliminacion(resumen))
            {
                if (pedido.ShowDialog(this) != DialogResult.OK)
                    return;

                try
                {
                    // 3. Una sola transacción: constancia + devolución de stock + borrado
                    ResultadoEliminacion resultado = new VentaNegocio().EliminarVentaConAuditoria(seleccionado.Id, pedido.Motivo, pedido.Responsable);

                    MessageBox.Show("Venta eliminada. Se devolvieron " + resultado.UnidadesRepuestas + " unidad(es) al stock y quedó registrada la eliminación.",
                                    "Listo", MessageBoxButtons.OK, MessageBoxIcon.Information);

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
            
         
        }

        public void OcultarColumnasDgvAgrup()
        {
            DGVVentas_Agrupadas.Columns["Id"].Visible = false;
            DGVVentas_Agrupadas.Columns["IdVenta"].Visible = false;
            DGVVentas_Agrupadas.Columns["Fecha"].Visible = false;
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

        private const string MetodoFiado = "FIADO";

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

        private static string NombreDeMetodo(Ventas venta)
        {
            string nombre = venta.metododepago != null ? venta.metododepago.MetodoPago : null;
            return string.IsNullOrWhiteSpace(nombre) ? "(sin método)" : nombre;
        }

        // Lo que cada venta aportó a cada medio de pago: una entrada por parte del pago (una venta pagada con Efectivo y
        // Mercado Pago aporta a los dos). Los cobros de deudores y las ventas sin partes cuentan con su único medio.
        private static IEnumerable<KeyValuePair<string, decimal>> PartesDeLaVenta(Ventas venta)
        {
            if (venta.Pagos != null && venta.Pagos.Count > 0)
            {
                foreach (PagoVenta pago in venta.Pagos)
                    yield return new KeyValuePair<string, decimal>(string.IsNullOrWhiteSpace(pago.Metodo) ? "(sin método)" : pago.Metodo, pago.Total);
            }
            else
            {
                yield return new KeyValuePair<string, decimal>(NombreDeMetodo(venta), venta.Total);
            }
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

            Font fuente = new Font("Microsoft Sans Serif", 12F);

            if (lista == null || lista.Count == 0)
            {
                string aviso = lista == null
                    ? "Total por método de pago: elegí una fecha y apretá FILTRAR."
                    : "Sin ventas en este período.";
                _panelDesglose.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(300, 0), Font = fuente, Text = aviso });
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

                    _panelDesglose.Controls.Add(new Label
                    {
                        AutoSize = true,
                        Font = fuente,
                        Text = titulo + " ="
                    });
                    _panelDesglose.Controls.Add(new Label
                    {
                        AutoSize = true,
                        Font = fuente,
                        Margin = new Padding(3, 0, 3, 11),
                        Text = m.Total.ToString("C2"),
                        ForeColor = m.Total > 0 ? Color.DarkGreen : Color.DarkRed
                    });
                }
            }

            _panelDesglose.ResumeLayout();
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
                Venta_Por_Producto_Negocio negocio = new Venta_Por_Producto_Negocio();
                int IdSeleccionado = Convert.ToInt32(DgvVentas.CurrentRow.Cells["Id"].Value);
                List<Venta_Por_Producto> detalle = negocio.ObtenerDetallePorId(IdSeleccionado);

                // Una venta pagada con varios medios lista, debajo de los productos, cada parte del pago con su propio recargo.
                // (Las filas de pago no son productos: llevan "PAGO ·" en el nombre y cantidad 0.)
                Ventas seleccionada = DgvVentas.CurrentRow.DataBoundItem as Ventas;
                if (seleccionada != null && !seleccionada.EsCobroDeuda && seleccionada.EsPagoMixto)
                    detalle.AddRange(FilasDePago(seleccionada));

                DGVVentas_Agrupadas.DataSource = detalle;
                OcultarColumnasDgvAgrup();
            }
            catch { }
        }
    }
}
