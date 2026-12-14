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
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace TPFinalNivel2_RuizDiaz
{
    public partial class frmCancelaroBajarDeuda : Form
    {
        string NombreDeudor;
        decimal montoDeudor;
        int idDeudor;

        public frmCancelaroBajarDeuda(string Nombre, decimal monto, int id)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
            AcceptButton = btnCobrar;   // Enter confirma el cobro (antes no hacía nada)
            NombreDeudor = Nombre;
            montoDeudor = monto;
            idDeudor = id;

            // Nombre, "DEBE:" e importe iban en posiciones fijas y un nombre largo pisaba al resto:
            // ahora se acomodan en fila según el ancho real de cada texto.
            lblNombreDeudor.SizeChanged += (s, e) => AcomodarEncabezado();
            lblDeuda.SizeChanged += (s, e) => AcomodarEncabezado();

            lblDeuda.Text = montoDeudor.ToString("N2");
            lblNombreDeudor.Text = NombreDeudor;
            AcomodarEncabezado();
        }

        private void AcomodarEncabezado()
        {
            const int margen = 26;
            lblNombreDeudor.Left = margen;
            label1.Left = lblNombreDeudor.Right + 10;     // "DEBE:"
            lblDeuda.Left = label1.Right + 10;
        }

        private void BtnAceptar_Click(object sender, EventArgs e)
        {
            try
            {
                MetodoDePagoNegocio negocio = new MetodoDePagoNegocio();

                if (string.IsNullOrWhiteSpace(cboMetodoPago.Text))
                {
                    MessageBox.Show("Seleccione el método de pago.", "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (!LectorNumerico.TryMonto(txtMontoPago.Text, out decimal montoIngresado))
                {
                    MessageBox.Show("Ingrese un monto válido mayor a 0.", "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtMontoPago.Focus();
                    return;
                }

                // No se cobra más de lo que el cliente debe: el saldo no puede quedar en negativo.
                // Se consulta la deuda actual (la que trajo la pantalla anterior pudo cambiar).
                decimal deudaActual = new ClienteNegocio().ObtenerDeudaActual(idDeudor);
                if (montoIngresado > deudaActual)
                {
                    MessageBox.Show($"El cliente debe {deudaActual:C}. No se puede cobrar un monto mayor ({montoIngresado:C}).",
                                    "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtMontoPago.Focus();
                    return;
                }

                int idmetodo = negocio.IdDelMetodo(cboMetodoPago.Text);

                // Confirmación
                if (MessageBox.Show($"¿Confirmar cobro de {montoIngresado:C}?", "Confirmar",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    ClienteNegocio negocio1 = new ClienteNegocio();

                    // Registramos en la tabla nueva
                    negocio1.RegistrarPago(this.idDeudor, montoIngresado, idmetodo);

                    decimal saldoNuevo = deudaActual - montoIngresado;
                    MessageBox.Show($"Cobro exitoso.\nNuevo saldo de cliente: {saldoNuevo:C}");

                   /* negocio.SumarAlFondo(idmetodo, montoIngresado); */

                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }

        }

        private void frmCancelaroBajarDeuda_Load(object sender, EventArgs e)
        {
            MetodoDePagoNegocio negocio = new MetodoDePagoNegocio();
            var lista = negocio.Listametodo();


            if (montoDeudor > 0)
            {
                lblDeuda.ForeColor = Color.Red;
            }

            else if(montoDeudor == 0)
            {
                lblDeuda.ForeColor = Color.Green;
            }

            if (lista != null && lista.Count > 0)
            {
                cboMetodoPago.DataSource = lista;
                cboMetodoPago.SelectedIndex = 0;
            }
            else
            {
                MessageBox.Show("No hay métodos de pago cargados.", "Advertencia", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }


        }

        private void label4_Click(object sender, EventArgs e)
        {

        }

        private void label2_Click(object sender, EventArgs e)
        {

        }

        private void cboMetodoPago_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        private void txtMontoPago_TextChanged(object sender, EventArgs e)
        {

        }

        private void label3_Click(object sender, EventArgs e)
        {

        }

        private void lblNombreDeudor_Click(object sender, EventArgs e)
        {

        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        private void lblDeuda_Click(object sender, EventArgs e)
        {

        }
    }
    }

