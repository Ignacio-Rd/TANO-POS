using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using TPFinalNivel2_RuizDiaz;
using Dominio;
using Negocios;
using Negocio_;
using Negocio_.Impresion;
using System.Globalization;

namespace TPFinalNivel2_RuizDiaz
{
    public partial class TOTAL_A_COBRAR : Form
    {
        // Variables globales del formulario
        private List<Articulos> _listaArticulos;
        private string _nombreMetodo;
        private decimal _subtotalSinRecargo;
        decimal totalacum;
        int metodopago;
        TICKET _ticketParaImprimir;
        int idventagenerada;
        bool _guardando;

        // Actualiza tu constructor
        public TOTAL_A_COBRAR(decimal total, decimal subtotal, List<Articulos> lista, int idMetodo, string nombreMetodo)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);

            _listaArticulos = lista;
            _nombreMetodo = nombreMetodo;
            metodopago = idMetodo;

            totalacum = total;              // El monto con recargo (para la DB)
            _subtotalSinRecargo = subtotal;  // El monto puro (para el Ticket)


            LblTotal.Text = total.ToString("C");
            AplicarDisenioCobro();
        }

        public void button1_Click(object sender, EventArgs e)
        {
            if (!GuardarVenta())
                return;

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        // Guarda la venta COMPLETA (venta, líneas, stock y pago) en una sola transacción: o queda todo o no queda nada.
        // Devuelve false si no se pudo guardar; en ese caso la base no cambió y se puede reintentar sin duplicar nada.
        private bool GuardarVenta()
        {
            // Si ya se guardó (por ejemplo, un segundo Enter o clic mientras se procesaba), no se vuelve a guardar.
            if (_ticketParaImprimir != null || _guardando)
                return _ticketParaImprimir != null;

            // Pago mixto: no se guarda hasta que todo el importe esté repartido entre los medios.
            if (_mixtoActivo && !_mixto.Completa)
            {
                MostrarAviso("Falta repartir $ " + _mixto.Saldo.ToString("N2") + " de la compra: elegí otro medio y Enter.", true);
                _txtMonto.Focus();
                return false;
            }

            _guardando = true;
            try
            {
                ResultadoVenta resultado = _mixtoActivo
                    ? new VentaNegocio().RegistrarVentaMixta(_listaArticulos, _mixto.ParaGuardar())
                    : new VentaNegocio().RegistrarVentaCompleta(
                        _listaArticulos, metodopago, _nombreMetodo, _subtotalSinRecargo, totalacum);

                idventagenerada = resultado.IdVenta;
                _ticketParaImprimir = resultado.Ticket;
                return true;
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Error al guardar la venta");
                MessageBox.Show("No se pudo guardar la venta. No se registró nada (ni la venta, ni el stock, ni el pago), " +
                                "así que podés volver a intentarlo." + Environment.NewLine + Environment.NewLine + "Detalle: " + ex.Message,
                                "Venta no guardada", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            finally
            {
                _guardando = false;
            }
        }

        private void TOTAL_A_COBRAR_FormClosing(object sender, FormClosingEventArgs e)
        {
            // Si _ticketParaImprimir ya tiene datos, es porque el button1 (Aceptar)
            // ya se ejecutó y la venta ESTÁ en la base de datos.
           // if (_ticketParaImprimir != null)
            //{
              //  this.DialogResult = DialogResult.OK;
            //}
        }

        private void Imprimir_PrintPage(object sender, PrintPageEventArgs e)
        {
            TICKET ticket = _ticketParaImprimir;

            Font fontNormal = new Font("Consolas", 9);
            Font fontHeader = new Font("Consolas", 12, FontStyle.Bold);
            Font fontTotal = new Font("Consolas", 11, FontStyle.Bold);

            int x = e.MarginBounds.Left;   // antes: 5
            int y = e.MarginBounds.Top;    // antes: 20
            int lineHeight = 14;

            // ------------------ ENCABEZADO ------------------
            e.Graphics.DrawString("--- KIOSCO 'EL TANO' ---", fontHeader, Brushes.Black, x, y);
            y += lineHeight * 2;
            e.Graphics.DrawString($"Venta Nº: {ticket.IdVenta}", fontNormal, Brushes.Black, x, y);
            y += lineHeight;
            e.Graphics.DrawString($"Fecha: {ticket.fechaVenta.ToString("dd/MM/yyyy HH:mm")}", fontNormal, Brushes.Black, x, y);
            y += lineHeight * 2;

            // ------------------ DETALLE ------------------
            e.Graphics.DrawString("----------------------------------", fontNormal, Brushes.Black, x, y);
            y += lineHeight;
            e.Graphics.DrawString("Cant.  Producto          Importe", fontNormal, Brushes.Black, x, y);
            y += lineHeight;
            e.Graphics.DrawString("----------------------------------", fontNormal, Brushes.Black, x, y);
            y += lineHeight;

            foreach (var linea in ticket.venta_Por_Productos)
            {
                string productoNombre = linea.Producto.Length > 20 ? linea.Producto.Substring(0, 20) : linea.Producto.PadRight(20);

                string lineaTexto =
                    linea.Cantidad.ToString().PadRight(6) +
                    productoNombre +
                    linea.PrecioUnitario.ToString("N2").PadLeft(7);

                e.Graphics.DrawString(lineaTexto, fontNormal, Brushes.Black, x, y);
                y += lineHeight;
            }

            // ------------------ TOTALES ------------------
            y += lineHeight;
            e.Graphics.DrawString("----------------------------------", fontNormal, Brushes.Black, x, y);
            y += lineHeight;

            e.Graphics.DrawString($"SUBTOTAL: {ticket.total.ToString("C")}", fontTotal, Brushes.Black, x, y);
            y += lineHeight;

            if (ticket.EsPagoMixto)
            {
                // Pago con varios medios: cada parte con su propio recargo (el recargo de un medio es solo sobre su parte).
                e.Graphics.DrawString("FORMA DE PAGO:", fontNormal, Brushes.Black, x, y);
                y += lineHeight;

                foreach (PagoVenta pago in ticket.Pagos.OrderBy(p => p.Orden))
                {
                    string nombre = pago.Descripcion.Length > 20 ? pago.Descripcion.Substring(0, 20) : pago.Descripcion.PadRight(20);
                    e.Graphics.DrawString(nombre + pago.Total.ToString("N2").PadLeft(12), fontNormal, Brushes.Black, x, y);
                    y += lineHeight;

                    if (pago.Recargo != 0m)
                    {
                        string detalle = "  (" + pago.MontoBase.ToString("N2") + (pago.Recargo > 0 ? " + rec. " : " - desc. ") + Math.Abs(pago.Recargo).ToString("N2") + ")";
                        e.Graphics.DrawString(detalle, fontNormal, Brushes.Black, x, y);
                        y += lineHeight;
                    }
                }

                e.Graphics.DrawString($"RECARGO TOTAL: {(ticket.TotalFinal - ticket.total).ToString("C")}", fontTotal, Brushes.Black, x, y);
                y += lineHeight * 2;
            }
            else
            {
                e.Graphics.DrawString($"RECARGO/IMP ({ticket.impuestos}): {(ticket.TotalFinal - ticket.total).ToString("C")}", fontTotal, Brushes.Black, x, y);
                y += lineHeight * 2;
            }

            e.Graphics.DrawString("TOTAL FINAL:", fontHeader, Brushes.Black, x, y);
            e.Graphics.DrawString(ticket.TotalFinal.ToString("C"), fontHeader, Brushes.Black, x + 100, y);
            y += lineHeight * 3;

            e.Graphics.DrawString("¡GRACIAS POR SU COMPRA!", fontNormal, Brushes.Black, x + 10, y);
        }


        private async void BtnImprimir_Click(object sender, EventArgs e)
        {
            BtnImprimir.Enabled = false;
            // Primero se guarda la venta completa (una sola transacción).
            if (!GuardarVenta())
            {
                BtnImprimir.Enabled = true;   // no se guardó nada: se puede reintentar
                return;
            }

            // La venta YA se guardó: pase lo que pase con la impresión, el formulario se cierra igual
            // (si quedara abierto, se podría volver a guardar la misma venta).
            try
            {
                string nombreImpresora = new ImpresionNeogcio().ObtenerImpresora();

                if (string.IsNullOrEmpty(nombreImpresora) || nombreImpresora == "Seleccione Impresora")
                {
                    MessageBox.Show("No has configurado ninguna impresora. Por favor, ve al menú de ajustes.", "Configuración Faltante");
                }
                else
                {
                    var resultado = await new ServicioImpresion().ImprimirAsync(
                        nombreImpresora,
                        pd => pd.PrintPage += new PrintPageEventHandler(Imprimir_PrintPage));

                    if (!resultado.Exito)
                    {
                        RegistrarError(resultado.Error, "Impresión de ticket");
                        MessageBox.Show("La venta se guardó, pero hubo un problema con la impresión: " + resultado.Error, "Impresión");
                    }
                }
            }
            catch (Exception ex)
            {
                RegistrarError(ex.Message, "Impresión de ticket");
                MessageBox.Show("La venta se guardó, pero no se pudo imprimir el ticket.", "Impresión");
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void RegistrarError(string mensaje, string origen)
        {
            try
            {
                // Crea (o abre) un archivo de texto en la carpeta de la aplicación
                string rutaLog = AppDomain.CurrentDomain.BaseDirectory + "log_errores.txt";

                using (System.IO.StreamWriter sw = new System.IO.StreamWriter(rutaLog, true))
                {
                    sw.WriteLine($"[{DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")}] - ORIGEN: {origen}");
                    sw.WriteLine($"ERROR: {mensaje}");
                    sw.WriteLine(new string('-', 50));
                }
            }
            catch
            {
                // Si no se puede ni escribir el log, no hacemos nada para no romper la app
            }
        }

        private void TOTAL_A_COBRAR_Load(object sender, EventArgs e)
        {
            lblMetodo.Text = _nombreMetodo;

            // El KeyDown ya está suscripto en el diseñador. Suscribirlo también acá hacía que un solo Enter
            // ejecutara el guardado dos veces (y la venta quedaba duplicada).
            this.KeyPreview = true;
        }

     


        private void btnAbrirFiado_Click(object sender, EventArgs e)
        {
            // El método FIADO se busca por nombre en la base: si no existe, no se puede fiar y se avisa en vez de fallar a medias.
            int idFiado;
            try { idFiado = IdsMetodoPago.Fiado; }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo consultar el método de pago FIADO: " + ex.Message);
                return;
            }
            if (idFiado == 0)
            {
                MessageBox.Show("No existe el método de pago FIADO en la base de datos, por eso no se puede fiar.", "Fiado");
                return;
            }

            // 1. Evitamos re-entrada deshabilitando el botón inmediatamente
            BtnFiar.Enabled = false;

            // 2. Usamos el 'using' para asegurar que el formulario se destruya al cerrar
            using (FIADO pantallaFiado = new FIADO(totalacum, _subtotalSinRecargo, _listaArticulos, idFiado, _nombreMetodo, idventagenerada))
            {
                // Importante: No llamar a ShowDialog directamente en un IF sin guardar el resultado
                DialogResult respuesta = pantallaFiado.ShowDialog();

                if (respuesta == DialogResult.OK)
                {
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    // Si el usuario canceló el fiado, volvemos a habilitar el botón
                    BtnFiar.Enabled = true;
                }
            }
        }

        private void TOTAL_A_COBRAR_KeyDown(object sender, KeyEventArgs e)
        {
            // Con el pago mixto abierto, el teclado (← → Enter Supr Esc) es de la carga de pagos.
            if (_mixtoActivo)
            {
                if (ManejarTeclaMixta(e))
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                return;
            }

            if (e.KeyCode == Keys.F2)
            {
                EntrarEnPagoMixto();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }

            else if (e.KeyCode == Keys.Enter)
            {
                button1_Click(sender, e);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            
            else if (e.KeyCode == Keys.Escape)
            {
                this.Close();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }




        }
    }
}
    
    





        
    