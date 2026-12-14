using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz;

namespace POS.Pruebas.Unitarias
{
    // Detalles que salieron de la auditoría QA: Esc cierra las ventanas, cantidades inválidas con '*', títulos legibles.
    // No se muestran ventanas ni se toca la base (no se dispara Load).
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    [SetCulture("es-AR")]
    public class PulidoQaPantallasTests
    {
        private static readonly BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;

        [Test]
        public void VentanaEstilizada_SeCierraConEsc()
        {
            using (var gastos = new GastosVarios())
            {
                Assert.That(gastos.CancelButton, Is.Not.Null, "Esc tiene que cerrar la ventana");
                Assert.That(((Button)gastos.CancelButton).DialogResult, Is.EqualTo(DialogResult.Cancel));
            }
        }

        [Test]
        public void CancelarOBajarDeuda_EnterConfirmaYEscCierra()
        {
            using (var f = new frmCancelaroBajarDeuda("Ana", 100m, 1))
            {
                Assert.That(f.AcceptButton, Is.Not.Null, "Enter tiene que confirmar el cobro");
                Assert.That(f.CancelButton, Is.Not.Null);
            }
        }

        [TestCase("Nueva venta", typeof(REGISTRADORA_DE_COMPRAS))]
        [TestCase("Gastos varios", typeof(GastosVarios))]
        [TestCase("Cancelar o bajar deuda", typeof(frmCancelaroBajarDeuda))]
        public void LosTitulosDeVentanaSonLegibles(string esperado, System.Type tipo)
        {
            Form f = tipo == typeof(frmCancelaroBajarDeuda)
                ? new frmCancelaroBajarDeuda("Ana", 100m, 1)
                : (Form)System.Activator.CreateInstance(tipo);
            using (f)
                Assert.That(f.Text, Is.EqualTo(esperado));
        }

        [TestCase('*', "0")]
        [TestCase('*', "-2")]
        [TestCase('*', "abc")]
        [TestCase('*', "2,5")]
        [TestCase('*', "")]
        public void AsteriscoConCantidadInvalida_NoSeEscribeYAvisa(char tecla, string escrito)
        {
            using (var caja = new REGISTRADORA_DE_COMPRAS())
            {
                var codigo = (TextBox)typeof(REGISTRADORA_DE_COMPRAS).GetField("codigo_Producto", Privado).GetValue(caja);
                var aviso = (Label)typeof(REGISTRADORA_DE_COMPRAS).GetField("lblAvisoCantidad", Privado).GetValue(caja);
                codigo.Text = escrito;

                var e = new KeyPressEventArgs(tecla);
                typeof(REGISTRADORA_DE_COMPRAS).GetMethod("codigo_Producto_KeyPress", Privado).Invoke(caja, new object[] { codigo, e });

                Assert.That(e.Handled, Is.True, "el '*' no tiene que quedar dentro del código");
                // (Visible no se puede leer sin mostrar la ventana: se comprueba el texto del cartel.)
                Assert.That(aviso.Text, Does.Contain("no válida"));
            }
        }

        [Test]
        public void AsteriscoConCantidadValida_FijaLaCantidad()
        {
            using (var caja = new REGISTRADORA_DE_COMPRAS())
            {
                var codigo = (TextBox)typeof(REGISTRADORA_DE_COMPRAS).GetField("codigo_Producto", Privado).GetValue(caja);
                var aviso = (Label)typeof(REGISTRADORA_DE_COMPRAS).GetField("lblAvisoCantidad", Privado).GetValue(caja);
                codigo.Text = "3";

                var e = new KeyPressEventArgs('*');
                typeof(REGISTRADORA_DE_COMPRAS).GetMethod("codigo_Producto_KeyPress", Privado).Invoke(caja, new object[] { codigo, e });

                Assert.That(e.Handled, Is.True);
                Assert.That(aviso.Text, Is.EqualTo("X 3"));
            }
        }
    }
}
