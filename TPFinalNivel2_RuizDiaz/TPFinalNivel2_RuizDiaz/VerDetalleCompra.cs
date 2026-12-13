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
    public partial class VerDetalleCompra : Form
    {
        List<DetalleCompra> detalle;

        PagoAProveedoresNegocio negocio = new PagoAProveedoresNegocio();

        decimal TotalCompra;

        int IdCompra;

        public VerDetalleCompra(int idcompra, decimal monto)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);

            IdCompra = idcompra;

            TotalCompra = monto;
        }

        private void OcultarColumna()
        {
            DgvDetalles.Columns["PrecioVenta"].Visible = false;
        }

        private void VerDetalleCompra_Load(object sender, EventArgs e)
        {
            lblTotal.Text = TotalCompra.ToString();

            try
            {
                detalle = negocio.listadetalle(IdCompra);
            }
            catch (Exception ex)
            {
                // La capa de negocio ya no muestra mensajes: si falla la consulta, avisa esta pantalla (y queda anotado en el registro).
                RegistroErrores.Registrar(ex, "Error al leer el detalle de la compra " + IdCompra);
                MessageBox.Show("No se pudo leer el detalle de la compra." + Environment.NewLine + Environment.NewLine + "Detalle: " + ex.Message,
                                "Detalle de compra", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (detalle.Count == 0)
            {
                MessageBox.Show("Esta compra no tiene productos cargados en el detalle.", "Detalle de compra",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            DgvDetalles.DataSource = detalle;

            OcultarColumna();

           
        }
    }
}
