using System;
using Negocio_;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    [TestFixture]
    [Category("Unitaria")]
    public class AjusteDePreciosTests
    {
        [TestCase("PORC_COSTOVENTA", "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto * (1 + @val/100), 2), Precio = ROUND(Precio * (1 + @val/100), 2)")]
        [TestCase("CIFRA_COSTOVENTA", "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto + @val, 2), Precio = ROUND(Precio + @val, 2)")]
        [TestCase("PORC_VENTA", "UPDATE Articulos SET Precio = ROUND(Precio * (1 + @val/100), 2)")]
        [TestCase("CIFRA_VENTA", "UPDATE Articulos SET Precio = ROUND(Precio + @val, 2)")]
        [TestCase("PORC_COSTO", "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto * (1 + @val/100), 2)")]
        [TestCase("CIFRA_COSTO", "UPDATE Articulos SET PrecioCosto = ROUND(PrecioCosto + @val, 2)")]
        public void SentenciaUpdate_DevuelveElUpdateDeCadaTipo(string tipo, string esperado)
        {
            Assert.That(AjusteDePrecios.SentenciaUpdate(tipo), Is.EqualTo(esperado));
        }

        [TestCase("TIPO_INEXISTENTE")]
        [TestCase("porc_venta")]   // distingue mayúsculas: los tags del formulario son exactos
        [TestCase("")]
        [TestCase(null)]
        public void SentenciaUpdate_ConTipoDesconocido_LanzaArgumentException(string tipo)
        {
            var error = Assert.Throws<ArgumentException>(() => AjusteDePrecios.SentenciaUpdate(tipo));

            Assert.That(error.ParamName, Is.EqualTo("tipoAjuste"));
        }

        [TestCase("PORC_COSTOVENTA", TipoAjustePrecio.PorcentajeCostoYVenta)]
        [TestCase("CIFRA_COSTOVENTA", TipoAjustePrecio.CifraCostoYVenta)]
        [TestCase("PORC_VENTA", TipoAjustePrecio.PorcentajeVenta)]
        [TestCase("CIFRA_VENTA", TipoAjustePrecio.CifraVenta)]
        [TestCase("PORC_COSTO", TipoAjustePrecio.PorcentajeCosto)]
        [TestCase("CIFRA_COSTO", TipoAjustePrecio.CifraCosto)]
        public void Parsear_ConvierteElTextoAlEnum_ySentenciaCoincide(string texto, TipoAjustePrecio esperado)
        {
            Assert.That(AjusteDePrecios.Parsear(texto), Is.EqualTo(esperado));
            Assert.That(AjusteDePrecios.SentenciaUpdate(esperado), Is.EqualTo(AjusteDePrecios.SentenciaUpdate(texto)));
        }

        [Test]
        public void SentenciaUpdate_ConEnumFueraDeRango_LanzaArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => AjusteDePrecios.SentenciaUpdate((TipoAjustePrecio)99));
        }
    }

    [TestFixture]
    [Category("Unitaria")]
    public class VentaPorProductoNegocioTests
    {
        [Test]
        public void AgregarVentaProducto_ConListaNula_LanzaArgumentNullException_SinTocarLaBase()
        {
            // La guarda va antes de cualquier consulta, así que no hace falta base de datos.
            var error = Assert.Throws<ArgumentNullException>(() =>
                new Venta_Por_Producto_Negocio().Agregar_Venta_Producto(null, DateTime.Now, 1, 0m, "Efectivo", 0m));

            Assert.That(error.ParamName, Is.EqualTo("producto_Vendidos"));
        }
    }
}
