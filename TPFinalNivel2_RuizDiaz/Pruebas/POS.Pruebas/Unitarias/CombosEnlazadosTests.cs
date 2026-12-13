using System.Collections.Generic;
using System.Windows.Forms;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // AltaArticulo elegía la marca y la categoría del artículo después de un Application.DoEvents(), "para que el DataSource se asiente".
    // Con ValueMember/DisplayMember fijados ANTES del DataSource y el combo dentro de su formulario (como en el evento Load),
    // el combo queda enlazado al instante y la selección funciona sin procesar mensajes pendientes.
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    public class CombosEnlazadosTests
    {
        private class Opcion
        {
            public int Id { get; set; }
            public string Descripcion { get; set; }
        }

        private static List<Opcion> Opciones()
        {
            return new List<Opcion>
            {
                new Opcion { Id = 3, Descripcion = "Bebidas" },
                new Opcion { Id = 7, Descripcion = "Limpieza" },
                new Opcion { Id = 9, Descripcion = "Almacén" }
            };
        }

        // Combo dentro de un formulario, enlazado en el mismo orden que AltaArticulo_Load.
        private static ComboBox ComboEnFormulario(Form formulario, bool formularioConHandle)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            formulario.Controls.Add(combo);
            if (formularioConHandle) { var h = formulario.Handle; }   // como el formulario ya abierto (evento Load)

            combo.ValueMember = "Id";
            combo.DisplayMember = "Descripcion";
            combo.DataSource = Opciones();
            return combo;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SelectedValue_EnseguidaDeAsignarElDataSource_ElijeLaOpcionCorrecta(bool conHandle)
        {
            using (var formulario = new Form())
            {
                ComboBox combo = ComboEnFormulario(formulario, conHandle);

                combo.SelectedValue = 7;

                Assert.That(combo.SelectedIndex, Is.EqualTo(1));
                Assert.That(combo.Text, Is.EqualTo("Limpieza"));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SelectedValue_ConUnIdQueNoEstaEnLaLista_NoElijeNada(bool conHandle)
        {
            using (var formulario = new Form())
            {
                ComboBox combo = ComboEnFormulario(formulario, conHandle);

                combo.SelectedValue = 999;

                Assert.That(combo.SelectedIndex, Is.EqualTo(-1));
            }
        }
    }
}
