using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Historial del deudor: en cada compra fiada se ve el pago parcial y lo que realmente quedó fiado, y lo entregado al fiar
    // ("PAGA AHORA") no aparece además como un pago suelto. El saldo de la última fila es la deuda actual. Con rollback.
    [TestFixture]
    [Category("Integracion")]
    public class HistorialDeudorIntegracionTests : BaseIntegracion
    {
        private static readonly DateTime Dia = new DateTime(2001, 5, 10);

        private int Venta(DateTime fecha, decimal total, int metodo, int? cliente)
        {
            return Insertar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@f, @t, @m, @c)",
                            P("@f", fecha), P("@t", total), P("@m", metodo), P("@c", cliente));
        }

        private void Cobro(int cliente, DateTime fecha, decimal monto)
        {
            Ejecutar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago) VALUES (@c, @f, @m, @mp)",
                     P("@c", cliente), P("@f", fecha), P("@m", monto), P("@mp", IdMetodo("Efectivo")));
        }

        [Test]
        public void CompraConPagoAlFiar_UnaSolaFila_ConPagoParcialYLoQueRealmenteSeFio()
        {
            int cliente = CrearCliente();
            int fiado = IdMetodo("FIADO"), efectivo = IdMetodo("Efectivo");

            int v1 = Venta(Dia.AddHours(9), 800m, fiado, cliente);           // fió todo
            DateTime alFiar = Dia.AddHours(10);
            int v2 = Venta(alFiar, 2400m, fiado, cliente);                    // fió 2400 y entregó 1000 en el momento
            Cobro(cliente, alFiar, 1000m);
            Cobro(cliente, Dia.AddHours(12), 500m);                          // pago posterior
            DateTime parcial = Dia.AddHours(15);
            int v3 = Venta(parcial, 300m, fiado, cliente);                    // fiado parcial viejo: fió 300...
            Venta(parcial, 200m, efectivo, null);                            // ...y pagó 200 aparte, en otra venta

            List<MovimientoCuenta> h = new ClienteNegocio().ListarHistorialMantenimiento(cliente);

            Assert.That(h, Has.Count.EqualTo(4), "el pago al fiar va en la fila de la compra, no como pago suelto");
            Assert.That(h.Select(m => m.IdVenta), Is.EqualTo(new[] { v3, 0, v2, v1 }), "del más nuevo al más viejo");

            MovimientoCuenta conPago = h[2];
            Assert.That(conPago.Tipo, Is.EqualTo(MovimientoCuenta.TipoFioConPagoParcial));
            Assert.That(conPago.Compra, Is.EqualTo(2400m));
            Assert.That(conPago.Pago, Is.EqualTo(1000m));
            Assert.That(conPago.Fio, Is.EqualTo(1400m));
            Assert.That(conPago.Saldo, Is.EqualTo(2200m), "800 + 1400");

            Assert.That(h[3].Tipo, Is.EqualTo(MovimientoCuenta.TipoFio));
            Assert.That(h[3].Pago, Is.Null);
            Assert.That(h[3].Fio, Is.EqualTo(800m));

            Assert.That(h[1].Tipo, Is.EqualTo(MovimientoCuenta.TipoPago));
            Assert.That(h[1].Pago, Is.EqualTo(500m));
            Assert.That(h[1].Saldo, Is.EqualTo(1700m));

            Assert.That(h[0].Compra, Is.EqualTo(500m), "300 fiado + 200 pagado aparte");
            Assert.That(h[0].Pago, Is.EqualTo(200m));
            Assert.That(h[0].Fio, Is.EqualTo(300m));
            Assert.That(h[0].Saldo, Is.EqualTo(2000m));

            decimal deuda = new ClienteNegocio().ObtenerDeudaActual(cliente);
            Assert.That(h[0].Saldo, Is.EqualTo(deuda), "el saldo del historial coincide con la deuda del cliente");
        }
    }
}
