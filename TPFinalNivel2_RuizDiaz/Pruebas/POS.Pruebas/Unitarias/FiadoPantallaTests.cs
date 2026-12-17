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
    // La pantalla de fiado muestra lo que el cliente se lleva, y en "PAGA AHORA" se escribe lo que entrega en el momento:
    // lo que se le suma a la deuda (total - lo que paga) se calcula solo. No se muestra la ventana ni se toca la base
    // (no se dispara Load).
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

        // Control.Visible da false mientras la ventana no se mostró; lo que importa es lo que se pidió (el estado propio del control).
        private static bool PedidoVisible(Control control)
        {
            return (bool)typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null)
                                        .Invoke(control, new object[] { 2 });
        }

        private static void Paga(FIADO pantalla, string texto) { Control<TextBox>(pantalla, "txtPagaAhora").Text = texto; }
        private static string SeLeSuma(FIADO pantalla) { return Control<Label>(pantalla, "lblSeLeSuma").Text; }
        private static string Aviso(FIADO pantalla) { return Control<Label>(pantalla, "lblAviso").Text; }

        [Test]
        public void MuestraUnaFilaPorProductoYPorDefectoSeFiaTodo()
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
                Assert.That(grilla.Rows[1].Cells["colSubtotal"].Value, Is.EqualTo(150m));
                Assert.That(Control<TextBox>(pantalla, "txtPagaAhora").Text, Is.Empty, "arranca sin pago: se fía todo");
                Assert.That(SeLeSuma(pantalla), Does.Contain("250,00"));
                Assert.That(PedidoVisible(Control<ComboBox>(pantalla, "cboPagaCon")), Is.False, "si no paga nada no hay método que elegir");
            }
        }

        [Test]
        public void LaListaEsSoloParaVer()
        {
            using (var pantalla = new FIADO(100m, 100m, Carrito((1, "Gaseosa", 100m, 1)), 11, "FIADO", 0))
            {
                var grilla = Control<DataGridView>(pantalla, "dgvSeLleva");

                Assert.That(grilla.ReadOnly, Is.True);
                Assert.That(grilla.Columns.Cast<DataGridViewColumn>().All(c => c.ReadOnly), Is.True);
                Assert.That(grilla.Columns.Contains("colAFiar"), Is.False, "ya no se reparte por unidades");
            }
        }

        // El caso del pedido: tiene que pagar 2.400, entrega 1.000 -> se le suman 1.400 a la deuda.
        [Test]
        public void PagaMil_SeLeSumaLoQueFalta()
        {
            using (var pantalla = new FIADO(2400m, 2400m, Carrito((1, "lalala", 800m, 3)), 11, "FIADO", 0))
            {
                Paga(pantalla, "1000");

                Assert.That(SeLeSuma(pantalla), Does.Contain("1.400,00"));
                Assert.That(Aviso(pantalla), Is.Empty);
                Assert.That(PedidoVisible(Control<ComboBox>(pantalla, "cboPagaCon")), Is.True, "ahora hay que elegir con qué paga");

                Paga(pantalla, "");   // se arrepiente: fía todo
                Assert.That(SeLeSuma(pantalla), Does.Contain("2.400,00"));
                Assert.That(PedidoVisible(Control<ComboBox>(pantalla, "cboPagaCon")), Is.False);
            }
        }

        [TestCase("1000,50", "1.399,50")]
        [TestCase("1000.50", "1.399,50")]
        [TestCase("0", "2.400,00")]
        [TestCase("2399,99", "0,01")]
        public void ElImporteSeLeeConComaOPunto(string paga, string seLeSuma)
        {
            using (var pantalla = new FIADO(2400m, 2400m, Carrito((1, "lalala", 800m, 3)), 11, "FIADO", 0))
            {
                Paga(pantalla, paga);

                Assert.That(SeLeSuma(pantalla), Does.Contain(seLeSuma));
                Assert.That(Aviso(pantalla), Is.Empty);
            }
        }

        // Con recargo el total ya lo trae: compra de 250 con 10 % = 275; paga 100 -> se le suman 175.
        [Test]
        public void ConRecargo_SeRestaDelTotalConRecargo()
        {
            var carrito = Carrito((1, "Gaseosa", 100m, 1), (2, "Papas", 50m, 3));
            using (var pantalla = new FIADO(275m, 250m, carrito, 11, "FIADO", 0))
            {
                Paga(pantalla, "100");

                Assert.That(Control<Label>(pantalla, "lblTotalCompra").Text, Does.Contain("275,00"));
                Assert.That(SeLeSuma(pantalla), Does.Contain("175,00"));
            }
        }

        [TestCase("2400")]
        [TestCase("3000")]
        [TestCase("abc")]
        [TestCase("-5")]
        [TestCase("10,005")]
        public void UnImporteQueNoSirve_AvisaYNoCalcula(string paga)
        {
            using (var pantalla = new FIADO(2400m, 2400m, Carrito((1, "lalala", 800m, 3)), 11, "FIADO", 0))
            {
                Paga(pantalla, paga);

                Assert.That(SeLeSuma(pantalla), Does.Contain("----"));
                Assert.That(Aviso(pantalla), Is.Not.Empty);
                Assert.That(PedidoVisible(Control<ComboBox>(pantalla, "cboPagaCon")), Is.False);
            }
        }

        [Test]
        public void PagaTodo_ExplicaQueNoHayNadaParaFiar()
        {
            using (var pantalla = new FIADO(2400m, 2400m, Carrito((1, "lalala", 800m, 3)), 11, "FIADO", 0))
            {
                Paga(pantalla, "2400");

                Assert.That(Aviso(pantalla), Does.Contain("no hay nada para fiar"));
            }
        }

        [Test]
        public void ConElCarritoVacio_NoFallaAlAbrir()
        {
            using (var pantalla = new FIADO(100m, 100m, new List<Articulos>(), 11, "FIADO", 0))
            {
                Assert.That(Control<DataGridView>(pantalla, "dgvSeLleva").Rows.Count, Is.EqualTo(0));
                Assert.That(SeLeSuma(pantalla), Does.Contain("100,00"));
            }
        }
    }
}
