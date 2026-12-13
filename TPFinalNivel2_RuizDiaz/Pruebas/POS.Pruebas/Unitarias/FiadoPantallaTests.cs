using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Dominio;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz;

namespace POS.Pruebas.Unitarias
{
    // La pantalla de fiado muestra lo que el cliente se lleva y cuántas unidades de cada cosa se fían:
    // "paga la gaseosa y fía las papas". No se muestra la ventana ni se toca la base (no se dispara Load).
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    [SetCulture("es-AR")]   // los montos se muestran con coma decimal; el servidor de CI usa en-US
    public class FiadoPantallaTests
    {
        private static List<Articulos> Carrito(params (int id, string nombre, decimal precio, int cantidad)[] lineas)
        {
            var lista = new List<Articulos>();
            foreach (var l in lineas)
                for (int i = 0; i < l.cantidad; i++)
                    lista.Add(new Articulos { Id = l.id, Nombre = l.nombre, Precio = l.precio });
            return lista;
        }

        private static T Control<T>(Form pantalla, string nombre) where T : Control
        {
            return (T)pantalla.Controls.Find(nombre, true).Single();
        }

        // Simula que el cajero escribió 'texto' en "A FIAR" de la fila y salió de la celda.
        private static void Escribir(FIADO pantalla, int fila, string texto)
        {
            var grilla = Control<DataGridView>(pantalla, "dgvSeLleva");
            grilla.Rows[fila].Cells["colAFiar"].Value = texto;
            typeof(FIADO).GetMethod("dgvSeLleva_CellEndEdit", BindingFlags.NonPublic | BindingFlags.Instance)
                         .Invoke(pantalla, new object[] { grilla, new DataGridViewCellEventArgs(grilla.Columns["colAFiar"].Index, fila) });
        }

        // Control.Visible da false mientras la ventana no se mostró; lo que importa es lo que se pidió (el estado propio del control).
        private static bool PedidoVisible(Control control)
        {
            return (bool)typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null)
                                        .Invoke(control, new object[] { 2 });
        }

        private static string Monto(Form pantalla) { return Control<TextBox>(pantalla, "txtSumaDeuda").Text; }

        [Test]
        public void MuestraUnaFilaPorProductoConLoQueSeLlevaYTodoParaFiar()
        {
            // 1 gaseosa de 100 y 3 papas de 50 = 250
            var carrito = Carrito((1, "Gaseosa", 100m, 1), (2, "Papas", 50m, 3));
            using (var pantalla = new FIADO(250m, 250m, carrito, 11, "FIADO", 0))
            {
                var grilla = Control<DataGridView>(pantalla, "dgvSeLleva");

                Assert.That(grilla.Rows.Count, Is.EqualTo(2));
                Assert.That(grilla.Rows[0].Cells["colProducto"].Value, Is.EqualTo("Gaseosa"));
                Assert.That(grilla.Rows[1].Cells["colProducto"].Value, Is.EqualTo("Papas"));
                Assert.That(grilla.Rows[1].Cells["colLleva"].Value, Is.EqualTo(3));
                Assert.That(grilla.Rows[1].Cells["colAFiar"].Value, Is.EqualTo(3), "por defecto se fía todo, como antes");
                Assert.That(Monto(pantalla), Is.EqualTo(250m.ToString("0.00")));
                Assert.That(Control<Label>(pantalla, "lblPagaAhora").Text, Does.Contain("0,00"));
                Assert.That(PedidoVisible(Control<ComboBox>(pantalla, "cboPagaCon")), Is.False, "si se fía todo no hay nada que pagar ahora");
            }
        }

        [Test]
        public void SoloLaColumnaAFiarSeEdita()
        {
            using (var pantalla = new FIADO(100m, 100m, Carrito((1, "Gaseosa", 100m, 1)), 11, "FIADO", 0))
            {
                var grilla = Control<DataGridView>(pantalla, "dgvSeLleva");
                var editables = grilla.Columns.Cast<DataGridViewColumn>().Where(c => !c.ReadOnly).Select(c => c.Name).ToList();

                Assert.That(editables, Is.EqualTo(new[] { "colAFiar" }));
            }
        }

        [Test]
        public void PagaLaGaseosaYFiaLasPapas_ElMontoAFiarEsSoloLoDeLasPapas()
        {
            var carrito = Carrito((1, "Gaseosa", 100m, 1), (2, "Papas", 50m, 3));
            using (var pantalla = new FIADO(250m, 250m, carrito, 11, "FIADO", 0))
            {
                Escribir(pantalla, 0, "0");   // la gaseosa la paga

                Assert.That(Monto(pantalla), Is.EqualTo(150m.ToString("0.00")));
                Assert.That(Control<Label>(pantalla, "lblPagaAhora").Text, Does.Contain("100,00"));
                Assert.That(Control<DataGridView>(pantalla, "dgvSeLleva").Rows[0].Cells["colFiado"].Value, Is.EqualTo(0m));
                Assert.That(PedidoVisible(Control<ComboBox>(pantalla, "cboPagaCon")), Is.True, "ahora hay que elegir con qué paga la gaseosa");

                Escribir(pantalla, 0, "1");   // se arrepiente: la fía también
                Assert.That(PedidoVisible(Control<ComboBox>(pantalla, "cboPagaCon")), Is.False);
            }
        }

        [Test]
        public void ConRecargo_ElMontoFiadoLlevaElMismoPorcentajeQueLaCompra()
        {
            // Subtotal 250, con 10% de recargo = 275. Fiar solo las papas (150 sin recargo) = 165.
            var carrito = Carrito((1, "Gaseosa", 100m, 1), (2, "Papas", 50m, 3));
            using (var pantalla = new FIADO(275m, 250m, carrito, 11, "FIADO", 0))
            {
                Escribir(pantalla, 0, "0");

                Assert.That(Monto(pantalla), Is.EqualTo(165m.ToString("0.00")));
            }
        }

        [Test]
        public void FiarMasDeLoQueSeLleva_SeCorrigeAlMaximo()
        {
            using (var pantalla = new FIADO(300m, 300m, Carrito((2, "Papas", 100m, 3)), 11, "FIADO", 0))
            {
                Escribir(pantalla, 0, "1");
                Escribir(pantalla, 0, "9");

                Assert.That(Control<DataGridView>(pantalla, "dgvSeLleva").Rows[0].Cells["colAFiar"].Value, Is.EqualTo(3));
                Assert.That(Monto(pantalla), Is.EqualTo(300m.ToString("0.00")));
                Assert.That(Control<Label>(pantalla, "lblAviso").Text, Is.Not.Empty);
            }
        }

        [TestCase("abc")]
        [TestCase("-1")]
        [TestCase("")]
        [TestCase("1,5")]
        public void UnValorInvalido_DejaLaCantidadAnterior(string texto)
        {
            using (var pantalla = new FIADO(300m, 300m, Carrito((2, "Papas", 100m, 3)), 11, "FIADO", 0))
            {
                Escribir(pantalla, 0, "2");
                Escribir(pantalla, 0, texto);

                Assert.That(Control<DataGridView>(pantalla, "dgvSeLleva").Rows[0].Cells["colAFiar"].Value, Is.EqualTo(2));
                Assert.That(Monto(pantalla), Is.EqualTo(200m.ToString("0.00")));
                Assert.That(Control<Label>(pantalla, "lblAviso").Text, Is.Not.Empty);
            }
        }

        [Test]
        public void ConElCarritoVacio_NoFallaAlAbrir()
        {
            using (var pantalla = new FIADO(100m, 100m, new List<Articulos>(), 11, "FIADO", 0))
            {
                Assert.That(Control<DataGridView>(pantalla, "dgvSeLleva").Rows.Count, Is.EqualTo(0));
                Assert.That(Monto(pantalla), Is.EqualTo(100m.ToString("0.00")));
            }
        }
    }
}
