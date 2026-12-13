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
    public partial class AgregarMetodo : Form
    {
        int id_metodopago = 0;
        string metodopago = null;

        public AgregarMetodo()
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
        }



        public AgregarMetodo(int id_metodo, string metodo_pago, decimal porcentaje, decimal fondo_inicial)
        {
            InitializeComponent();
            Diseno.Estilizador.Aplicar(this);
            id_metodopago = id_metodo;
            metodopago = metodo_pago;
            txtMetodoDePago.Text = metodo_pago;
            txtPorcentaje.Text = porcentaje.ToString();
            txtFondoInicial.Text = fondo_inicial.ToString();

            btnAgregarMetodo.Text = "Modificar";
            this.Text = "Modificar método de pago";
            
        }



        private void btnAgregarMetodo_Click(object sender, EventArgs e)
        {
            MetodoDePagoNegocio negocio = new MetodoDePagoNegocio();

            if ( string.IsNullOrEmpty(txtMetodoDePago.Text) ||
                string.IsNullOrEmpty(txtPorcentaje.Text))
            {
                MessageBox.Show("Complete todos los campos.", "Atención",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // El porcentaje es un recargo: no puede ser negativo.
            if (!LectorNumerico.TryMontoOCero(txtPorcentaje.Text, out decimal porcentajeIngresado))
            {
                MessageBox.Show("El porcentaje debe ser un número igual o mayor a 0.", "Atención",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Efectivo se busca por nombre en el cierre de caja y en el tablero: no se le puede cambiar el nombre.
            if (metodopago == MetodoDePagoNegocio.MetodoEfectivo && txtMetodoDePago.Text.Trim() != MetodoDePagoNegocio.MetodoEfectivo)
            {
                MessageBox.Show("Al método Efectivo no se le puede cambiar el nombre.", "Atención",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // El fondo inicial puede quedar vacío (se toma como 0), pero si se escribe tiene que ser un número no negativo.
            decimal fondoInicial = 0m;
            if (!string.IsNullOrWhiteSpace(txtFondoInicial.Text) &&
                !LectorNumerico.TryMontoOCero(txtFondoInicial.Text, out fondoInicial))
            {
                MessageBox.Show("El fondo inicial debe ser un número igual o mayor a 0.", "Atención",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (metodopago != null && id_metodopago > 0)
                {
                    // ✅ Usás directamente id_metodopago, sin volver a buscarlo
                    negocio.modificarMetodoPago(
                        id_metodopago,
                        txtMetodoDePago.Text,
                        porcentajeIngresado,
                        fondoInicial);
                    MessageBox.Show("✅ Método modificado correctamente.", "Éxito",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    Metodo_de_pago metodo = new Metodo_de_pago();
                    metodo.MetodoPago = txtMetodoDePago.Text;
                    metodo.porcentaje = porcentajeIngresado;
                    metodo.FondoInicial = fondoInicial;
                    negocio.agregarMetodopago(metodo);
                    MessageBox.Show("✅ Método agregado correctamente.", "Éxito",
                                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                this.Close(); // ← cierra el formulario al terminar
            }
            catch (InvalidOperationException ex)
            {
                // Nombre repetido o vacío: es un dato a corregir, no un fallo del sistema.
                MessageBox.Show(ex.Message, "Atención", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message, "Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
