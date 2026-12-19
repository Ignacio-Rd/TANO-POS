using System;
using System.Drawing.Printing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Dominio;
using Negocio_;
using Negocio_.Impresion;
using Negocios;
using TPFinalNivel2_RuizDiaz.Informes;

namespace TPFinalNivel2_RuizDiaz.Caja
{
    // Al cerrar la caja de un turno: arma el informe de fondos de la franja EXACTA del turno (inicio a cierre, con segundos)
    // y lo manda directo a la impresora configurada (Ctrl+P), o a la predeterminada de Windows si no hay ninguna.
    //
    // El turno ya quedó cerrado en la base ANTES de llamar acá: si no hay impresora o falla, solo se avisa y se ofrece
    // reintentar o ver el informe en pantalla. Nunca sale una excepción de este método.
    internal static class ImpresionCierreCaja
    {
        private const string Titulo = "Cierre de caja";

        public static async Task ImprimirAsync(IWin32Window dueno, TurnoCaja turno)
        {
            if (turno == null || !turno.FechaHoraCierre.HasValue)
                return;

            string franja = "turno N° " + turno.Id + ", del " + turno.FechaHoraInicio.ToString("dd/MM/yyyy HH:mm:ss") +
                            " al " + turno.FechaHoraCierre.Value.ToString("dd/MM/yyyy HH:mm:ss");

            ImpresionInformeCaja impresion;
            try
            {
                InformeCaja datos = await Task.Run(() =>
                    new Venta_Por_Producto_Negocio().ObtenerResumenInforme(turno.FechaHoraInicio, turno.FechaHoraCierre.Value));
                impresion = ImpresionInformeCaja.ParaTurno(datos, turno);
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Cierre de caja: armar el informe del " + franja);
                MessageBox.Show(dueno,
                    "La caja quedó cerrada (" + franja + "), pero no se pudo armar el informe:" + Environment.NewLine + ex.Message +
                    Environment.NewLine + Environment.NewLine + "Podés sacarlo después desde \"Ver informe de fondos\" con ese horario.",
                    Titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            while (true)
            {
                string error = await IntentarImprimirAsync(impresion);
                if (error == null)
                    return;

                RegistroErrores.Registrar(error, "Cierre de caja: imprimir el informe del " + franja);
                DialogResult respuesta = MessageBox.Show(dueno,
                    "La caja quedó cerrada, pero no se pudo imprimir el informe del " + franja + "." + Environment.NewLine + Environment.NewLine +
                    error + Environment.NewLine + Environment.NewLine +
                    "Sí: reintentar la impresión" + Environment.NewLine +
                    "No: ver el informe en pantalla" + Environment.NewLine +
                    "Cancelar: seguir sin imprimir",
                    Titulo, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);

                if (respuesta == DialogResult.Yes)
                    continue;

                if (respuesta == DialogResult.No)
                    MostrarEnPantalla(dueno, impresion);
                return;
            }
        }

        // null si salió bien; si no, el motivo.
        private static async Task<string> IntentarImprimirAsync(ImpresionInformeCaja impresion)
        {
            try
            {
                string cola = ImpresoraAUsar();
                if (string.IsNullOrWhiteSpace(cola))
                    return "No hay ninguna impresora instalada en Windows.";

                Negocio_.Impresion.ResultadoImpresion resultado = await new ServicioImpresion().ImprimirAsync(cola, pd => impresion.Enganchar(pd));
                return resultado.Exito ? null : resultado.Error;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        // La configurada en el sistema (Ctrl+P); si no hay, la predeterminada de Windows.
        private static string ImpresoraAUsar()
        {
            string configurada = null;
            try { configurada = new ImpresionNeogcio().ObtenerImpresora(); }
            catch (Exception ex) { RegistroErrores.Registrar(ex, "Cierre de caja: leer la impresora configurada"); }

            if (!string.IsNullOrWhiteSpace(configurada) && configurada != "Seleccione Impresora")
                return configurada;

            return new PrinterSettings().PrinterName;
        }

        private static void MostrarEnPantalla(IWin32Window dueno, ImpresionInformeCaja impresion)
        {
            try
            {
                using (var visor = new VerInformeEnPantalla { Impresion = impresion })
                    visor.ShowDialog(dueno);
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar(ex, "Cierre de caja: ver el informe en pantalla");
                MessageBox.Show(dueno, "No se pudo mostrar el informe: " + ex.Message, Titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
