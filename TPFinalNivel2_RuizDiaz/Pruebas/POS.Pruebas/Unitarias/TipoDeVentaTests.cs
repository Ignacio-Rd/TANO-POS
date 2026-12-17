using System.Collections.Generic;
using Dominio;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // La columna "Tipo" del historial: venta común, venta fiada o cobro de deuda.
    [TestFixture]
    [Category("Unitaria")]
    public class TipoDeVentaTests
    {
        private static Ventas ConPagos(params string[] metodos)
        {
            var v = new Ventas { metododepago = new Metodo_de_pago { MetodoPago = string.Join(" + ", metodos) } };
            foreach (string m in metodos)
                v.Pagos.Add(new PagoVenta { Metodo = m, Total = 100m });
            return v;
        }

        [Test]
        public void VentaComun()
        {
            Assert.That(ConPagos("Efectivo").Tipo, Is.EqualTo("Venta"));
        }

        [Test]
        public void VentaConPagoMixto_EsUnaVentaComun()
        {
            Ventas v = ConPagos("Efectivo", "Mercado Pago");
            Assert.That(v.Tipo, Is.EqualTo("Venta"));
            Assert.That(v.EsFiado, Is.False);
        }

        [TestCase("FIADO")]
        [TestCase("Fiado")]
        public void VentaFiada(string metodo)
        {
            Ventas v = ConPagos(metodo);
            Assert.That(v.Tipo, Is.EqualTo("Venta fiada"));
            Assert.That(v.EsFiado, Is.True);
        }

        [Test]
        public void VentaFiadaSinPartesCargadas_SeReconocePorElMetodo()
        {
            var v = new Ventas { metododepago = new Metodo_de_pago { MetodoPago = "FIADO" }, Pagos = new List<PagoVenta>() };
            Assert.That(v.Tipo, Is.EqualTo("Venta fiada"));
        }

        [Test]
        public void CobroDeDeuda_AunqueSeaEnEfectivo()
        {
            Ventas v = ConPagos("Efectivo");
            v.EsCobroDeuda = true;
            Assert.That(v.Tipo, Is.EqualTo("Cobro de deuda"));
            Assert.That(v.EsFiado, Is.False);
        }

        [Test]
        public void LoEntregadoAlFiar_NoSeLlamaCobroDeDeuda()
        {
            Ventas v = ConPagos("Mercado Pago");
            v.EsCobroDeuda = true;
            v.EsEntregadoAlFiar = true;
            Assert.That(v.Tipo, Is.EqualTo("Entregado al fiar"));
            Assert.That(v.EsFiado, Is.False);
        }

        [Test]
        public void SinMetodoNiPartes_NoFalla()
        {
            Assert.That(new Ventas().Tipo, Is.EqualTo("Venta"));
        }
    }
}
