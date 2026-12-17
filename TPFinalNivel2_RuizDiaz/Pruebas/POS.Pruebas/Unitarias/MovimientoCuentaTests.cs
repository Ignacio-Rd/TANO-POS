using System;
using System.Collections.Generic;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Historial del deudor: pago parcial, lo que realmente se fió y saldo después de cada movimiento.
    [TestFixture]
    [Category("Unitaria")]
    public class MovimientoCuentaTests
    {
        private static readonly DateTime Dia = new DateTime(2026, 12, 16, 10, 0, 0);

        [Test]
        public void FioTodo_SinPagoParcial()
        {
            MovimientoCuenta m = ClienteNegocio.MovimientoFiado(Dia, 7, 800m, 0m, 0m);
            Assert.That(m.Tipo, Is.EqualTo(MovimientoCuenta.TipoFio));
            Assert.That(m.Compra, Is.EqualTo(800m));
            Assert.That(m.Pago, Is.Null);
            Assert.That(m.Fio, Is.EqualTo(800m));
        }

        [Test]
        public void PagaAhoraAlFiar_LoEntregadoSeDescuentaDeLoFiado()
        {
            MovimientoCuenta m = ClienteNegocio.MovimientoFiado(Dia, 7, 2400m, 1000m, 0m);
            Assert.That(m.Tipo, Is.EqualTo(MovimientoCuenta.TipoFioConPagoParcial));
            Assert.That(m.Compra, Is.EqualTo(2400m));
            Assert.That(m.Pago, Is.EqualTo(1000m));
            Assert.That(m.Fio, Is.EqualTo(1400m));
        }

        [Test]
        public void FiadoParcialAnterior_LoPagadoAparteSeSumaALaCompra()
        {
            MovimientoCuenta m = ClienteNegocio.MovimientoFiado(Dia, 7, 300m, 0m, 200m);
            Assert.That(m.Compra, Is.EqualTo(500m));
            Assert.That(m.Pago, Is.EqualTo(200m));
            Assert.That(m.Fio, Is.EqualTo(300m));
        }

        [Test]
        public void Saldo_SubeConLoFiadoYBajaConLosPagos()
        {
            var lista = new List<MovimientoCuenta>
            {
                ClienteNegocio.MovimientoFiado(Dia, 1, 2400m, 1000m, 0m),
                new MovimientoCuenta { Fecha = Dia.AddHours(1), Tipo = MovimientoCuenta.TipoPago, Pago = 1500m },
                ClienteNegocio.MovimientoFiado(Dia.AddHours(2), 2, 800m, 0m, 0m)
            };

            ClienteNegocio.CalcularSaldos(lista);

            Assert.That(lista[0].Saldo, Is.EqualTo(1400m));
            Assert.That(lista[1].Saldo, Is.EqualTo(-100m), "pagó de más: queda a favor");
            Assert.That(lista[2].Saldo, Is.EqualTo(700m));
        }
    }
}
