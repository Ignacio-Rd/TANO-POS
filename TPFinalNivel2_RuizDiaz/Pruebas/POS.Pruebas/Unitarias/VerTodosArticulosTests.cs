using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Dominio;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz;

namespace POS.Pruebas.Unitarias
{
    // Pantalla Artículos: después de BUSCAR por marca o rubro tiene que aparecer "VER TODOS" para volver a la lista completa.
    // Sin base: se llama al método que muestra el resultado de la búsqueda con una lista armada acá.
    [TestFixture]
    [Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    public class VerTodosArticulosTests
    {
        private static readonly BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;

        private static T Campo<T>(Form1 pantalla, string nombre)
        {
            return (T)typeof(Form1).GetField(nombre, Privado).GetValue(pantalla);
        }

        private static void Invocar(Form1 pantalla, string metodo, params object[] argumentos)
        {
            typeof(Form1).GetMethod(metodo, Privado).Invoke(pantalla, argumentos);
        }

        // Visible devuelve false mientras la ventana no se muestra: se lee el estado propio del control.
        private static bool MarcadoVisible(Control control)
        {
            const int StateVisible = 0x2;
            return (bool)typeof(Control).GetMethod("GetState", Privado).Invoke(control, new object[] { StateVisible });
        }

        private static Articulos Articulo(int id, string codigo)
        {
            return new Articulos
            {
                Id = id, codigo = codigo, Nombre = "Art " + codigo, Descripcion = "d",
                Marca = new Marca { Id = 1, Descripcion = "M" }, Categoria = new categoria { Id = 1, Descripcion = "R" },
                PrecioCosto = 10m, Precio = 20m, Stock = 1
            };
        }

        [Test]
        public void BuscarPorMarcaORubro_MuestraVerTodos_yVerTodosVuelveALaListaCompleta()
        {
            using (var pantalla = new Form1())
            {
                pantalla.CreateControl();
                var completa = new List<Articulos> { Articulo(int.MaxValue - 2, "A"), Articulo(int.MaxValue - 1, "B"), Articulo(int.MaxValue, "C") };
                typeof(Form1).GetField("listaArticulos", Privado).SetValue(pantalla, completa);

                var grilla = Campo<DataGridView>(pantalla, "dgvArticulos");
                var verTodos = Campo<Button>(pantalla, "_btnVerTodos");
                var filtroNombre = Campo<TextBox>(pantalla, "txtFiltro");
                var filtroCodigo = Campo<TextBox>(pantalla, "_txtFiltroCodigo");
                filtroNombre.Text = "algo";
                filtroCodigo.Text = "X";
                Assume.That(MarcadoVisible(verTodos), Is.False);

                var encontrados = new List<Articulos> { completa[1] };
                Invocar(pantalla, "MostrarBusqueda", encontrados);

                Assert.That(grilla.DataSource, Is.SameAs(encontrados));
                Assert.That(MarcadoVisible(verTodos), Is.True, "después de BUSCAR tiene que aparecer VER TODOS");
                Assert.That(filtroNombre.Text, Is.Empty, "el filtro por nombre no se aplica a la búsqueda: se vacía");
                Assert.That(filtroCodigo.Text, Is.Empty);

                Invocar(pantalla, "MostrarTodos");   // lo que hace el clic (PerformClick no funciona sin mostrar la ventana)

                Assert.That(grilla.DataSource, Is.SameAs(completa));
                Assert.That(MarcadoVisible(verTodos), Is.False);
            }
        }
    }
}
