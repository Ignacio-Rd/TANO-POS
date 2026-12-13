using System;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Un cobro a un cliente no puede ser de cero ni de más de lo que debe: el saldo nunca queda en negativo.
    [TestFixture]
    [Category("Integracion")]
    public class CobroDeudaClienteIntegracionTests : BaseIntegracion
    {
        private static void Fiar(int cliente, decimal total)
        {
            Ejecutar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (GETDATE(), @t, @m, @c)",
                     P("@t", total), P("@m", IdMetodo("FIADO")), P("@c", cliente));
        }

        private static int Pagos(int cliente)
        {
            return Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente));
        }

        [Test]
        public void RegistrarPago_DeUnMontoMenorALaDeuda_BajaElSaldo()
        {
            int cliente = CrearCliente();
            Fiar(cliente, 500m);

            new ClienteNegocio().RegistrarPago(cliente, 200m, IdMetodo("Efectivo"));

            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(300m));
        }

        [Test]
        public void RegistrarPago_DeTodaLaDeuda_DejaElSaldoEnCero()
        {
            int cliente = CrearCliente();
            Fiar(cliente, 500m);
            new ClienteNegocio().RegistrarPago(cliente, 200m, IdMetodo("Efectivo"));

            new ClienteNegocio().RegistrarPago(cliente, 300m, IdMetodo("Efectivo"));

            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(0m));
        }

        [Test]
        public void RegistrarPago_DeMasDeLoQueDebe_SeRechazaYNoSeGuardaNada()
        {
            int cliente = CrearCliente();
            Fiar(cliente, 500m);

            Assert.Throws<InvalidOperationException>(() =>
                new ClienteNegocio().RegistrarPago(cliente, 500.01m, IdMetodo("Efectivo")));

            Assert.That(Pagos(cliente), Is.EqualTo(0));
            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(500m));
        }

        [Test]
        public void RegistrarPago_AUnClienteQueNoDebeNada_SeRechaza()
        {
            int cliente = CrearCliente();

            Assert.Throws<InvalidOperationException>(() =>
                new ClienteNegocio().RegistrarPago(cliente, 10m, IdMetodo("Efectivo")));

            Assert.That(Pagos(cliente), Is.EqualTo(0));
        }

        [Test]
        public void RegistrarPago_DespuesDeCobrarTodo_NoPermiteCobrarDeNuevo()
        {
            int cliente = CrearCliente();
            Fiar(cliente, 100m);
            new ClienteNegocio().RegistrarPago(cliente, 100m, IdMetodo("Efectivo"));

            Assert.Throws<InvalidOperationException>(() =>
                new ClienteNegocio().RegistrarPago(cliente, 1m, IdMetodo("Efectivo")));

            Assert.That(Pagos(cliente), Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(-50)]
        public void RegistrarPago_DeCeroONegativo_SeRechaza(int monto)
        {
            int cliente = CrearCliente();
            Fiar(cliente, 500m);

            Assert.Throws<ArgumentException>(() =>
                new ClienteNegocio().RegistrarPago(cliente, monto, IdMetodo("Efectivo")));

            Assert.That(Pagos(cliente), Is.EqualTo(0));
        }
    }
}
