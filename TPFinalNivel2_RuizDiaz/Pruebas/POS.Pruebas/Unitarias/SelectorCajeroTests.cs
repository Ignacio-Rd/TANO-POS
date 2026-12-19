using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Dominio;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz.Caja;

namespace POS.Pruebas.Unitarias
{
    // Desplegable de cajeros: orden alfabético, autocompletado y, sobre todo, que volver al cajero vigente
    // después de responder "No" no dispare otra elección (sin bucles de eventos).
    [TestFixture]
    [Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    public class SelectorCajeroTests
    {
        private static readonly Empleado Ana = new Empleado { Id = 1, Nombre = "Ana" };
        private static readonly Empleado Luis = new Empleado { Id = 2, Nombre = "Luis" };
        private static readonly Empleado Lucia = new Empleado { Id = 3, Nombre = "Lucía" };
        private static readonly Empleado Marta = new Empleado { Id = 4, Nombre = "Marta" };

        private ComboBox _combo;
        private SelectorCajero _selector;
        private List<Empleado> _elegidos;

        [SetUp]
        public void Preparar()
        {
            _combo = new ComboBox();
            _selector = new SelectorCajero(_combo);
            _elegidos = new List<Empleado>();
            _selector.Elegido += e => _elegidos.Add(e);
        }

        [TearDown]
        public void Liberar()
        {
            _combo.Dispose();
        }

        [Test]
        public void Cargar_OrdenaPorNombreYMuestraAlVigenteSinAvisarEleccion()
        {
            _selector.Cargar(new[] { Marta, Ana, Luis }, Luis);

            Assert.That(_combo.Items.Cast<Empleado>().Select(e => e.Nombre), Is.EqualTo(new[] { "Ana", "Luis", "Marta" }));
            Assert.That(_combo.SelectedItem, Is.EqualTo(Luis));
            Assert.That(_elegidos, Is.Empty);
        }

        [Test]
        public void Cargar_TieneAutocompletadoMientrasSeEscribe()
        {
            Assert.That(_combo.AutoCompleteMode, Is.EqualTo(AutoCompleteMode.SuggestAppend));
            Assert.That(_combo.AutoCompleteSource, Is.EqualTo(AutoCompleteSource.ListItems));
            Assert.That(_combo.DropDownStyle, Is.EqualTo(ComboBoxStyle.DropDown));
        }

        [Test]
        public void ConfirmarOtroCajero_AvisaUnaVez()
        {
            _selector.Cargar(new[] { Ana, Luis }, Ana);

            _combo.SelectedItem = Luis;
            _selector.ConfirmarSeleccionActual();

            Assert.That(_elegidos, Is.EqualTo(new[] { Luis }));
        }

        [Test]
        public void NombreQueNoExiste_AvisaYVuelveAlVigenteSinElegir()
        {
            _selector.Cargar(new[] { Ana, Luis }, Ana);
            var avisos = new List<string>();
            _selector.SinCoincidencia += texto => avisos.Add(texto);

            _combo.Text = "Ana GómezMar";
            _selector.ConfirmarSeleccionActual();

            Assert.That(avisos, Is.EqualTo(new[] { "Ana GómezMar" }));
            Assert.That(_elegidos, Is.Empty);
            Assert.That(_combo.SelectedItem, Is.EqualTo(Ana));
        }

        [Test]
        public void TextoVacio_VuelveAlVigenteSinAvisar()
        {
            _selector.Cargar(new[] { Ana, Luis }, Ana);
            var avisos = new List<string>();
            _selector.SinCoincidencia += texto => avisos.Add(texto);

            _combo.SelectedIndex = -1;
            _combo.Text = "  ";
            _selector.ConfirmarSeleccionActual();

            Assert.That(avisos, Is.Empty);
            Assert.That(_elegidos, Is.Empty);
            Assert.That(_combo.SelectedItem, Is.EqualTo(Ana));
        }

        [Test]
        public void RespondeNo_VolverAlVigenteNoDisparaOtraEleccion()
        {
            _selector.Cargar(new[] { Ana, Luis }, Ana);
            // Como hace la pantalla: si el usuario dice "No", se vuelve a mostrar al vigente desde el mismo aviso.
            _selector.Elegido += e => _selector.MostrarVigente(Ana);

            _combo.SelectedItem = Luis;
            _selector.ConfirmarSeleccionActual();

            Assert.That(_elegidos, Has.Count.EqualTo(1), "una sola elección: restaurar no vuelve a preguntar");
            Assert.That(_combo.SelectedItem, Is.EqualTo(Ana));
            Assert.That(_selector.Vigente, Is.EqualTo(Ana));
        }

        [Test]
        public void ConfirmarAlMismoVigente_NoAvisa()
        {
            _selector.Cargar(new[] { Ana, Luis }, Ana);

            _selector.ConfirmarSeleccionActual();

            Assert.That(_elegidos, Is.Empty);
        }

        [Test]
        public void SinCajaAbierta_ConfirmarAlPrimero_Avisa()
        {
            _selector.Cargar(new[] { Ana, Luis }, null);
            Assert.That(_combo.SelectedIndex, Is.EqualTo(-1));

            _combo.SelectedItem = Ana;
            _selector.ConfirmarSeleccionActual();

            Assert.That(_elegidos, Is.EqualTo(new[] { Ana }));
        }

        [Test]
        public void NombreEscritoSinElegirDeLaLista_SeReconoceSinImportarMayusculas()
        {
            _selector.Cargar(new[] { Ana, Luis, Marta }, Ana);

            _combo.SelectedIndex = -1;
            _combo.Text = "marta";
            _selector.ConfirmarSeleccionActual();

            Assert.That(_elegidos, Is.EqualTo(new[] { Marta }));
        }

        [Test]
        public void ComienzoUnico_SeReconoce_ComienzoAmbiguo_VuelveAlVigente()
        {
            _selector.Cargar(new[] { Ana, Luis, Lucia, Marta }, Ana);

            _combo.SelectedIndex = -1;
            _combo.Text = "Ma";
            _selector.ConfirmarSeleccionActual();
            Assert.That(_elegidos, Is.EqualTo(new[] { Marta }));

            _combo.SelectedIndex = -1;
            _combo.Text = "Lu";   // Luis o Lucía
            _selector.ConfirmarSeleccionActual();
            Assert.That(_elegidos, Has.Count.EqualTo(1));
            Assert.That(_combo.SelectedItem, Is.EqualTo(Ana));
        }

        [Test]
        public void ElVigenteDesactivadoSigueApareciendoEnLaLista()
        {
            _selector.Cargar(new[] { Luis }, Ana);

            Assert.That(_combo.Items.Cast<Empleado>(), Does.Contain(Ana));
            Assert.That(_combo.SelectedItem, Is.EqualTo(Ana));
        }
    }
}
