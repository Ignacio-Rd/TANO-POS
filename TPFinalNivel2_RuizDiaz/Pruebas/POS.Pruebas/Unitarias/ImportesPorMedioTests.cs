using System.Collections.Generic;
using System.Linq;
using Dominio;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Lo que cada fila del historial aporta a cada medio de pago (panel de totales de la izquierda).
    [TestFixture]
    [Category("Unitaria")]
    public class ImportesPorMedioTests
    {
        private static Ventas Fila(decimal total, params KeyValuePair<string, decimal>[] partes)
        {
            var v = new Ventas { Total = total, metododepago = new Metodo_de_pago { MetodoPago = string.Join(" + ", partes.Select(p => p.Key)) } };
            int orden = 1;
            foreach (var p in partes)
                v.Pagos.Add(new PagoVenta { Orden = orden++, Metodo = p.Key, Total = p.Value });
            return v;
        }

        private static KeyValuePair<string, decimal> Parte(string medio, decimal total)
        {
            return new KeyValuePair<string, decimal>(medio, total);
        }

        [Test]
        public void VentaFiadaSinPago_TodoVaAlFiado()
        {
            var importes = Fila(2400m, Parte("FIADO", 2400m)).ImportesPorMedio().ToList();

            Assert.That(importes, Is.EqualTo(new[] { Parte(Ventas.MedioFiado, 2400m) }));
        }

        [Test]
        public void VentaFiadaConPagoAlFiar_AlFiadoVaSoloLoQueQuedoDebiendo()
        {
            Ventas v = Fila(2400m, Parte("FIADO", 2400m));
            v.PagadoAlFiar = 1000m;

            Assert.That(v.ImportesPorMedio().ToList(), Is.EqualTo(new[] { Parte(Ventas.MedioFiado, 1400m) }));
        }

        [Test]
        public void ElFiadoNuncaQuedaNegativo()
        {
            Ventas v = Fila(100m, Parte("FIADO", 100m));
            v.PagadoAlFiar = 150m;

            Assert.That(v.ImportesPorMedio().Single().Value, Is.EqualTo(0m));
        }

        [Test]
        public void ElCobroDeLoEntregadoAlFiar_VaASuMedio()
        {
            Ventas cobro = Fila(1000m, Parte("Efectivo", 1000m));
            cobro.EsCobroDeuda = true;

            Assert.That(cobro.ImportesPorMedio().ToList(), Is.EqualTo(new[] { Parte("Efectivo", 1000m) }));
        }

        [Test]
        public void PagoMixto_UnaEntradaPorMedio()
        {
            var importes = Fila(1000m, Parte("Efectivo", 600m), Parte("Mercado Pago", 440m)).ImportesPorMedio().ToList();

            Assert.That(importes, Is.EqualTo(new[] { Parte("Efectivo", 600m), Parte("Mercado Pago", 440m) }));
        }

        [Test]
        public void SinPartesCargadas_UsaElMedioYElTotalDeLaVenta()
        {
            var v = new Ventas { Total = 800m, PagadoAlFiar = 300m, metododepago = new Metodo_de_pago { MetodoPago = "Fiado" } };

            Assert.That(v.ImportesPorMedio().ToList(), Is.EqualTo(new[] { Parte(Ventas.MedioFiado, 500m) }));
        }

        [Test]
        public void SinMedio_NoFalla()
        {
            var v = new Ventas { Total = 50m };

            Assert.That(v.ImportesPorMedio().ToList(), Is.EqualTo(new[] { Parte("(sin método)", 50m) }));
        }
    }
}
