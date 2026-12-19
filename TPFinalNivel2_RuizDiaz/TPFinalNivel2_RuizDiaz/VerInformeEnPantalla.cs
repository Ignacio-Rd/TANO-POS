using System;
using System.Drawing.Printing;
using System.Windows.Forms;
using TPFinalNivel2_RuizDiaz.Informes;

namespace TPFinalNivel2_RuizDiaz
{
    // Muestra el informe de caja en pantalla, hoja por hoja (Anterior / Siguiente).
    // El dibujo es el mismo de la impresión: Informes/ImpresionInformeCaja.cs.
    public partial class VerInformeEnPantalla : Form
    {
        private int _totalPaginas;

        // El informe ya armado (datos + período). Se asigna antes de mostrar la ventana.
        public ImpresionInformeCaja Impresion { get; set; }

        public VerInformeEnPantalla()
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
        }

        private void VerInformeEnPantalla_Shown(object sender, EventArgs e)
        {
            if (Impresion == null)
            {
                MessageBox.Show("No hay datos para mostrar.", "Sin datos",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var pd = new PrintDocument();
            pd.PrintController = new PreviewPrintController();
            pd.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
            Impresion.Enganchar(pd);
            Disposed += (s, a) => pd.Dispose();

            ppcInforme.Document = pd;
            ppcInforme.AutoZoom = true;

            // Genera todas las páginas para saber cuántas son.
            pd.Print();
            _totalPaginas = ((PreviewPrintController)pd.PrintController).GetPreviewPageInfo().Length;
            ppcInforme.StartPage = 0;
        }

        private void btnSiguiente_Click(object sender, EventArgs e)
        {
            if (ppcInforme.StartPage < _totalPaginas - 1)
                ppcInforme.StartPage++;
        }

        private void btnAnterior_Click(object sender, EventArgs e)
        {
            if (ppcInforme.StartPage > 0)
                ppcInforme.StartPage--;
        }
    }
}
