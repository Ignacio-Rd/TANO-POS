using Dominio;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Los textos del resumen de una venta fiada en el historial: responden "¿fió todo o pagó una parte?" y cómo le quedó la cuenta.
    [TestFixture]
    [SetCulture("es-AR")]   // los montos se muestran con coma decimal; el servidor de CI usa en-US
    public class DetalleVentaFiadaTests
    {
        [Test]
        public void SinPago_DiceQueFioElTotal()
        {
            var d = new DetalleVentaFiada { Cliente = "maite", Total = 800m, DeudaAntes = 7900m };

            Assert.That(d.EsPagoParcial, Is.False);
            Assert.That(d.Veredicto, Is.EqualTo("Fió el total de la compra"));
            Assert.That(d.QuePago, Does.StartWith("No entregó nada").And.Contains("800,00"));
            Assert.That(d.Cuenta, Does.StartWith("Debía").And.Contains("7.900,00").And.Contains("le quedó debiendo").And.Contains("8.700,00"));
        }

        [Test]
        public void ConPagoACuenta_DiceCuantoEntregoConQueYCuantoFio()
        {
            var d = new DetalleVentaFiada
            {
                Cliente = "maite", Total = 2400m, PagoEnElMomento = 1000m, MetodoPagoEnElMomento = "Mercado Pago", IdCobro = 4
            };

            Assert.That(d.EsPagoParcial, Is.True);
            Assert.That(d.Veredicto, Does.StartWith("Pago parcial").And.Contains("\"Entregado al fiar\""), "avisa dónde está lo entregado");
            Assert.That(d.QuePago, Does.StartWith("Entregó").And.Contains("1.000,00 con Mercado Pago").And.Contains("fió").And.Contains("1.400,00"));
            Assert.That(d.DeudaDespues, Is.EqualTo(1400m));
        }

        [Test]
        public void FiadoParcialAnterior_DiceLoQuePagoAparteYEnQueVenta()
        {
            var d = new DetalleVentaFiada
            {
                Cliente = "Juan", Total = 150m, IdVentaPagadaAparte = 12, TotalPagadoAparte = 100m, MetodoPagadoAparte = "Efectivo"
            };

            Assert.That(d.EsPagoParcial, Is.True);
            Assert.That(d.Veredicto, Is.EqualTo("Pago parcial"));
            Assert.That(d.QuePago, Does.StartWith("Fió").And.Contains("150,00").And.Contains("100,00 con Efectivo").And.Contains("venta N.º 12"));
            Assert.That(d.TotalDeLaCompra, Is.EqualTo(250m));
            Assert.That(d.SeSumoALaDeuda, Is.EqualTo(150m));
        }

        [Test]
        public void SiTeniaSaldoAFavor_DiceLoQueLeQuedoAFavor()
        {
            var d = new DetalleVentaFiada { Cliente = "Ana", Total = 300m, DeudaAntes = -500m };

            Assert.That(d.Cuenta, Does.Contain("le quedó a favor").And.Contains("200,00"));
        }
    }
}
