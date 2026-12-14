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
    // Después de modificar un artículo desde la caja, lo que ya está cargado en la venta tiene que mostrar los datos nuevos
    // y el total tiene que recalcularse. No se muestra la ventana ni se toca la base (no se dispara Load).
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    [Apartment(ApartmentState.STA)]
    [SetCulture("es-AR")]
    public class RegistradoraModificarArticuloTests
    {
        private static readonly BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;

        private static Articulos Art(int id, string nombre, decimal precio)
        {
            return new Articulos { Id = id, Nombre = nombre, Precio = precio, codigo = "C" + id };
        }

        private static T Campo<T>(REGISTRADORA_DE_COMPRAS caja, string nombre)
        {
            return (T)typeof(REGISTRADORA_DE_COMPRAS).GetField(nombre, Privado).GetValue(caja);
        }

        private static void Cargar(REGISTRADORA_DE_COMPRAS caja, params Articulos[] unidades)
        {
            var lista = Campo<List<Articulos>>(caja, "listaArticulos");
            lista.AddRange(unidades);
            typeof(REGISTRADORA_DE_COMPRAS).GetField("total_acumulado", Privado).SetValue(caja, unidades.Sum(a => a.Precio));
        }

        private static void Actualizar(REGISTRADORA_DE_COMPRAS caja, Articulos actualizado)
        {
            typeof(REGISTRADORA_DE_COMPRAS).GetMethod("ActualizarArticuloEnLaVenta", Privado).Invoke(caja, new object[] { actualizado });
        }

        private static decimal Total(REGISTRADORA_DE_COMPRAS caja) { return Campo<decimal>(caja, "total_acumulado"); }

        [Test]
        public void CambiaElPrecio_ActualizaTodasLasUnidadesYElTotal()
        {
            using (var caja = new REGISTRADORA_DE_COMPRAS())
            {
                var gaseosa = Art(1, "Gaseosa", 100m);
                Cargar(caja, gaseosa, gaseosa, gaseosa, Art(2, "Papas", 50m));   // 3 gaseosas y 1 papas = 350

                Actualizar(caja, Art(1, "Gaseosa 500", 120m));

                var lista = Campo<List<Articulos>>(caja, "listaArticulos");
                Assert.That(lista.Count, Is.EqualTo(4), "no se agregan ni se quitan unidades");
                Assert.That(lista.Where(a => a.Id == 1).All(a => a.Precio == 120m && a.Nombre == "Gaseosa 500"), Is.True);
                Assert.That(lista.Single(a => a.Id == 2).Precio, Is.EqualTo(50m), "los demás artículos no se tocan");
                Assert.That(Total(caja), Is.EqualTo(410m));   // 3 x 120 + 50
            }
        }

        [Test]
        public void ElTotalDeLaPantallaSeActualiza()
        {
            using (var caja = new REGISTRADORA_DE_COMPRAS())
            {
                Cargar(caja, Art(1, "Gaseosa", 100m));

                Actualizar(caja, Art(1, "Gaseosa", 250m));

                var etiqueta = (Label)caja.Controls.Find("lbl_precio", true).Single();
                Assert.That(etiqueta.Text, Is.EqualTo(250m.ToString("C")));
            }
        }

        [Test]
        public void ArticuloQueNoEstaEnLaVenta_NoCambiaNada()
        {
            using (var caja = new REGISTRADORA_DE_COMPRAS())
            {
                Cargar(caja, Art(1, "Gaseosa", 100m));

                Actualizar(caja, Art(9, "Otro", 999m));

                Assert.That(Campo<List<Articulos>>(caja, "listaArticulos").Single().Precio, Is.EqualTo(100m));
                Assert.That(Total(caja), Is.EqualTo(100m));
            }
        }

        [Test]
        public void BajaDePrecio_RecalculaElTotalHaciaAbajo()
        {
            using (var caja = new REGISTRADORA_DE_COMPRAS())
            {
                Cargar(caja, Art(1, "Gaseosa", 100m), Art(1, "Gaseosa", 100m));

                Actualizar(caja, Art(1, "Gaseosa", 80m));

                Assert.That(Total(caja), Is.EqualTo(160m));
            }
        }

        [Test]
        public void LaCajaTieneElBotonYElAtajoParaModificar()
        {
            using (var caja = new REGISTRADORA_DE_COMPRAS())
            {
                var boton = caja.Controls.Find("btnModificarArticulo", true).SingleOrDefault();

                Assert.That(boton, Is.Not.Null);
                Assert.That(boton.Text, Is.EqualTo("Modificar artículo"));
                Assert.That(typeof(REGISTRADORA_DE_COMPRAS).GetMethod("ModificarArticuloDesdeLaCaja", Privado), Is.Not.Null);
            }
        }
    }
}
