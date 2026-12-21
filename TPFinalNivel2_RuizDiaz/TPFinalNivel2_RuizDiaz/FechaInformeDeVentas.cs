using System;
using System.Drawing.Printing;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using Negocios;
using TPFinalNivel2_RuizDiaz.Informes;

namespace TPFinalNivel2_RuizDiaz
{
    // "Ver informe de fondos": elige un día con horario o un rango de días y muestra el informe de caja
    // (vista previa para imprimir, o en pantalla). El dibujo está en Informes/ImpresionInformeCaja.cs,
    // el mismo que se imprime al cerrar la caja de un turno.
    public partial class FechaInformeDeVentas : Form
    {
        public FechaInformeDeVentas()
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
        }

        private void FechaInformeDeVentas_Load(object sender, EventArgs e)
        {
            rbtnFechaEspecifica.Checked = true;
            GbFechaEspecifica.Enabled = true;
            DtmInformeDesde.Value = DateTime.Today;
            DtmInformeHasta.Value = DateTime.Today.AddHours(23).AddMinutes(59);
        }

        private void rbtnFechaEspecifica_CheckedChanged(object sender, EventArgs e)
        {
            GpbRangoFecha.Enabled = false;
            GbFechaEspecifica.Enabled = true;
        }

        private void rbtnRangoFecha_CheckedChanged(object sender, EventArgs e)
        {
            GbFechaEspecifica.Enabled = false;
            GpbRangoFecha.Enabled = true;
        }

        private void BtnPedirInforme_Click(object sender, EventArgs e)
        {
            ImpresionInformeCaja impresion = ArmarInforme();
            if (impresion == null)
                return;

            using (var pd = new PrintDocument())
            using (var ppd = new PrintPreviewDialog { Document = pd })
            {
                // La vista previa dibuja las hojas y después "Imprimir" las vuelve a dibujar: el informe se reinicia en BeginPrint.
                pd.DocumentName = impresion.NombreDocumento;
                impresion.Enganchar(pd);
                ppd.ShowDialog(this);
            }
        }

        private void BtnVerEnPantalla_Click(object sender, EventArgs e)
        {
            ImpresionInformeCaja impresion = ArmarInforme();
            if (impresion == null)
                return;

            using (var visor = new VerInformeEnPantalla { Impresion = impresion })
            {
                visor.ShowDialog(this);
            }
        }

        // Valida el rango elegido y consulta el informe. null si el rango no es válido o la consulta falló (ya se avisó).
        private ImpresionInformeCaja ArmarInforme()
        {
            DateTime desde, hasta;
            if (!ObtenerRango(out desde, out hasta))
                return null;

            try
            {
                Cursor = Cursors.WaitCursor;
                InformeCaja datos = new Venta_Por_Producto_Negocio().ObtenerResumenInforme(desde, hasta);
                return new ImpresionInformeCaja(datos, desde, hasta);
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Informe de fondos");
                MessageBox.Show("No se pudo armar el informe: " + ex.Message, "Informe de fondos",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private bool ObtenerRango(out DateTime desde, out DateTime hasta)
        {
            desde = hasta = DateTime.MinValue;

            if (rbtnFechaEspecifica.Checked)
            {
                // Un solo día con rango horario.
                if (DtmInformeDesde.Value.TimeOfDay > DtmInformeHasta.Value.TimeOfDay)
                {
                    MessageBox.Show("La hora de inicio no puede ser mayor a la hora de fin.", "Rango Inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                DateTime dia = DtmInforme.Value.Date;
                desde = dia.AddHours(DtmInformeDesde.Value.Hour).AddMinutes(DtmInformeDesde.Value.Minute);
                hasta = dia.AddHours(DtmInformeHasta.Value.Hour).AddMinutes(DtmInformeHasta.Value.Minute).AddSeconds(59);
                return true;
            }

            // Rango de días completos: de las 00:00:00 del primero a las 23:59:59 del último.
            if (DtmInformeFecha1.Value.Date > DtmFechaInforme2.Value.Date)
            {
                MessageBox.Show("La fecha de inicio no puede ser mayor a la fecha fin.", "Rango Inválido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            desde = DtmInformeFecha1.Value.Date;
            hasta = DtmFechaInforme2.Value.Date.AddDays(1).AddSeconds(-1);
            return true;
        }
    }
}
