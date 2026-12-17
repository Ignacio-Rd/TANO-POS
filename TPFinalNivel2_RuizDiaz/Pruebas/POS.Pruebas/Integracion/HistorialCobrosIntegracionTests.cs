using System;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Historial de ventas: cada fila dice qué es (venta, venta fiada o cobro de deuda) y de quién, y el detalle de un cobro
    // sale de PAGOS_DEUDORES (nunca de la venta que tenga el mismo número). Datos sembrados en 2001 (rollback automático).
    [TestFixture]
    [Category("Integracion")]
    public class HistorialCobrosIntegracionTests : BaseIntegracion
    {
        private static readonly DateTime Dia = new DateTime(2001, 4, 9);

        private int _efectivo, _fiado;

        [SetUp]
        public void PrepararMetodos()
        {
            _efectivo = IdMetodo("Efectivo");
            _fiado = IdMetodo("FIADO");
        }

        private int Venta(DateTime fecha, decimal total, int metodo, int? cliente = null)
        {
            return Insertar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@f, @t, @m, @c)",
                            P("@f", fecha), P("@t", total), P("@m", metodo), P("@c", cliente));
        }

        private int Cobro(int cliente, DateTime fecha, decimal monto, int metodo)
        {
            return Insertar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago) VALUES (@c, @f, @m, @mp)",
                            P("@c", cliente), P("@f", fecha), P("@m", monto), P("@mp", metodo));
        }

        private static string NombreDe(int cliente)
        {
            return Escalar<string>("SELECT Nombre FROM Clientes WHERE Id = @c", P("@c", cliente));
        }

        // ---------- Tipo y cliente de cada fila ----------

        [Test]
        public void FiltrarFecha_CadaFilaDiceQueEsYDeQuien()
        {
            int cliente = CrearCliente();
            int comun = Venta(Dia.AddHours(9), 500m, _efectivo);
            int fiada = Venta(Dia.AddHours(10), 2400m, _fiado, cliente);
            int cobro = Cobro(cliente, Dia.AddHours(11), 1000m, _efectivo);

            var lista = new VentaNegocio().FiltrarFecha(Dia);

            Ventas vComun = lista.Single(v => !v.EsCobroDeuda && v.Id == comun);
            Ventas vFiada = lista.Single(v => !v.EsCobroDeuda && v.Id == fiada);
            Ventas vCobro = lista.Single(v => v.EsCobroDeuda && v.Id == cobro);

            Assert.That(vComun.Tipo, Is.EqualTo(Ventas.TipoVenta));
            Assert.That(vComun.Cliente, Is.Empty);
            Assert.That(vFiada.Tipo, Is.EqualTo(Ventas.TipoVentaFiada));
            Assert.That(vFiada.Cliente, Is.EqualTo(NombreDe(cliente)));
            Assert.That(vCobro.Tipo, Is.EqualTo(Ventas.TipoCobroDeuda));
            Assert.That(vCobro.Cliente, Is.EqualTo(NombreDe(cliente)));
        }

        [Test]
        public void ConsultaRangoYListarVentas_TambienTraenElCliente()
        {
            int cliente = CrearCliente();
            int fiada = Venta(Dia.AddHours(10), 300m, _fiado, cliente);
            int cobro = Cobro(cliente, Dia.AddHours(11), 100m, _efectivo);

            decimal deuda;
            var rango = new VentaNegocio().ConsultaRango(Dia, Dia.AddDays(1).AddSeconds(-1), out deuda);
            Assert.That(rango.Single(v => !v.EsCobroDeuda && v.Id == fiada).Cliente, Is.EqualTo(NombreDe(cliente)));
            Assert.That(rango.Single(v => v.EsCobroDeuda && v.Id == cobro).Cliente, Is.EqualTo(NombreDe(cliente)));

            var todas = new VentaNegocio().Listar_ventas();
            Assert.That(todas.Single(v => !v.EsCobroDeuda && v.Id == fiada).Cliente, Is.EqualTo(NombreDe(cliente)));
        }

        // La lista que se ve al abrir el historial (sin filtrar) también muestra los cobros de deuda, no solo las ventas.
        [Test]
        public void ListarVentas_IncluyeLosCobrosDeDeuda()
        {
            int cliente = CrearCliente();
            int fiada = Venta(Dia.AddHours(10), 2400m, _fiado, cliente);
            int cobro = Cobro(cliente, Dia.AddHours(11), 1000m, _efectivo);

            var todas = new VentaNegocio().Listar_ventas();

            Ventas vCobro = todas.Single(v => v.EsCobroDeuda && v.Id == cobro);
            Assert.That(vCobro.Tipo, Is.EqualTo(Ventas.TipoCobroDeuda));
            Assert.That(vCobro.Total, Is.EqualTo(1000m));
            Assert.That(vCobro.Cliente, Is.EqualTo(NombreDe(cliente)));
            Assert.That(vCobro.metododepago.MetodoPago, Is.EqualTo("Efectivo"));
            Assert.That(todas.Single(v => !v.EsCobroDeuda && v.Id == fiada).Tipo, Is.EqualTo(Ventas.TipoVentaFiada));
        }

        // Lo entregado al fiar (mismo cliente y misma hora que la venta fiada) se llama "Entregado al fiar", no "Cobro de deuda",
        // en las tres listas del historial: es la misma plata que muestra el detalle de esa venta y no se tiene que contar dos veces.
        [Test]
        public void LoEntregadoAlFiar_TieneSuPropioTipoEnLasTresListas()
        {
            int cliente = CrearCliente(), otro = CrearCliente();
            DateTime hora = Dia.AddHours(10);
            Venta(hora, 2400m, _fiado, cliente);
            int alFiar = Cobro(cliente, hora, 1000m, _efectivo);
            int deuda = Cobro(cliente, Dia.AddHours(12), 300m, _efectivo);   // pago de deuda de otro momento
            int deOtro = Cobro(otro, hora, 50m, _efectivo);                  // otro cliente a la misma hora

            decimal saldo;
            var listas = new[]
            {
                new VentaNegocio().FiltrarFecha(Dia),
                new VentaNegocio().ConsultaRango(Dia, Dia.AddDays(1).AddSeconds(-1), out saldo),
                new VentaNegocio().Listar_ventas()
            };

            foreach (var lista in listas)
            {
                Assert.That(lista.Single(v => v.EsCobroDeuda && v.Id == alFiar).Tipo, Is.EqualTo(Ventas.TipoEntregadoAlFiar));
                Assert.That(lista.Single(v => v.EsCobroDeuda && v.Id == deuda).Tipo, Is.EqualTo(Ventas.TipoCobroDeuda));
                Assert.That(lista.Single(v => v.EsCobroDeuda && v.Id == deOtro).Tipo, Is.EqualTo(Ventas.TipoCobroDeuda));
            }
        }

        // ---------- Totales por medio de pago (panel de la izquierda) ----------

        // Fía 2.400 y entrega 1.000 en efectivo al fiar; además una venta común de 500 en efectivo y un cobro de deuda de
        // otro momento. Con FILTRAR y con FILTRAR RANGO: al fiado van solo los 1.400 fiados, y al efectivo 1.000 + 500 + 300.
        [Test]
        public void TotalesPorMedio_DelFiadoSeDescuentaLoEntregadoAlFiar()
        {
            int cliente = CrearCliente();
            DateTime hora = Dia.AddHours(10);
            int fiada = Venta(hora, 2400m, _fiado, cliente);
            Cobro(cliente, hora, 1000m, _efectivo);
            Venta(Dia.AddHours(11), 500m, _efectivo);
            Cobro(cliente, Dia.AddHours(12), 300m, _efectivo);

            decimal deuda;
            var porFecha = new VentaNegocio().FiltrarFecha(Dia);
            var porRango = new VentaNegocio().ConsultaRango(Dia, Dia.AddDays(1).AddSeconds(-1), out deuda);

            foreach (var lista in new[] { porFecha, porRango })
            {
                var totales = lista.SelectMany(v => v.ImportesPorMedio())
                                   .GroupBy(p => p.Key)
                                   .ToDictionary(g => g.Key, g => g.Sum(p => p.Value));

                Assert.That(totales[Ventas.MedioFiado], Is.EqualTo(1400m));
                Assert.That(totales["Efectivo"], Is.EqualTo(1800m));
                Assert.That(lista.Single(v => !v.EsCobroDeuda && v.Id == fiada).PagadoAlFiar, Is.EqualTo(1000m));
                Assert.That(lista.Single(v => !v.EsCobroDeuda && v.Id == fiada).Total, Is.EqualTo(2400m), "la fila sigue mostrando el total de la compra");
            }
        }

        // ---------- Detalle de una venta fiada ----------

        // Ya debía 500 (fió 700 y pagó 200). Hoy fía 2.400 sin entregar nada: fió el total y le quedó debiendo 2.900.
        [Test]
        public void DetalleVentaFiada_SinPago_FioElTotal()
        {
            int cliente = CrearCliente();
            Venta(Dia.AddHours(8), 700m, _fiado, cliente);
            Cobro(cliente, Dia.AddHours(9), 200m, _efectivo);
            Venta(Dia.AddHours(10).AddMinutes(30), 999m, _efectivo);          // una venta común a otra hora no cuenta
            int fiada = Venta(Dia.AddHours(10), 2400m, _fiado, cliente);

            DetalleVentaFiada d = new VentaNegocio().ObtenerDetalleVentaFiada(fiada);

            Assert.That(d.Cliente, Is.EqualTo(NombreDe(cliente)));
            Assert.That(d.EsPagoParcial, Is.False);
            Assert.That(d.PagoEnElMomento, Is.EqualTo(0m));
            Assert.That(d.IdCobro, Is.Null);
            Assert.That(d.IdVentaPagadaAparte, Is.Null);
            Assert.That(d.SeSumoALaDeuda, Is.EqualTo(2400m));
            Assert.That(d.DeudaAntes, Is.EqualTo(500m));
            Assert.That(d.DeudaDespues, Is.EqualTo(2900m));
        }

        // "PAGA AHORA": el cobro tiene el mismo cliente y la misma hora que la venta. No cuenta como deuda "de antes".
        [Test]
        public void DetalleVentaFiada_ConPagoACuenta_EsPagoParcial()
        {
            int cliente = CrearCliente();
            DateTime hora = Dia.AddHours(10);
            int fiada = Venta(hora, 2400m, _fiado, cliente);
            int cobro = Cobro(cliente, hora, 1000m, _efectivo);

            DetalleVentaFiada d = new VentaNegocio().ObtenerDetalleVentaFiada(fiada);

            Assert.That(d.EsPagoParcial, Is.True);
            Assert.That(d.IdCobro, Is.EqualTo(cobro));
            Assert.That(d.PagoEnElMomento, Is.EqualTo(1000m));
            Assert.That(d.MetodoPagoEnElMomento, Is.EqualTo("Efectivo"));
            Assert.That(d.SeSumoALaDeuda, Is.EqualTo(1400m));
            Assert.That(d.DeudaAntes, Is.EqualTo(0m));
            Assert.That(d.DeudaDespues, Is.EqualTo(1400m));
        }

        // El cobro de OTRO cliente a la misma hora no es un pago de esta venta.
        [Test]
        public void DetalleVentaFiada_ElCobroDeOtroClienteNoCuenta()
        {
            int cliente = CrearCliente(), otro = CrearCliente();
            DateTime hora = Dia.AddHours(10);
            int fiada = Venta(hora, 2400m, _fiado, cliente);
            Cobro(otro, hora, 1000m, _efectivo);

            DetalleVentaFiada d = new VentaNegocio().ObtenerDetalleVentaFiada(fiada);

            Assert.That(d.EsPagoParcial, Is.False);
            Assert.That(d.SeSumoALaDeuda, Is.EqualTo(2400m));
        }

        // Fiado parcial anterior: lo que no fió quedó como otra venta, sin cliente, a la misma hora.
        [Test]
        public void DetalleVentaFiada_FiadoParcialAnterior_MuestraLoPagadoAparte()
        {
            int cliente = CrearCliente();
            DateTime hora = Dia.AddHours(10);
            int fiada = Venta(hora, 150m, _fiado, cliente);
            int pagada = Venta(hora, 100m, _efectivo);

            DetalleVentaFiada d = new VentaNegocio().ObtenerDetalleVentaFiada(fiada);

            Assert.That(d.EsPagoParcial, Is.True);
            Assert.That(d.IdVentaPagadaAparte, Is.EqualTo(pagada));
            Assert.That(d.TotalPagadoAparte, Is.EqualTo(100m));
            Assert.That(d.MetodoPagadoAparte, Is.EqualTo("Efectivo"));
            Assert.That(d.TotalDeLaCompra, Is.EqualTo(250m));
            Assert.That(d.SeSumoALaDeuda, Is.EqualTo(150m));
            Assert.That(d.DeudaDespues, Is.EqualTo(150m));
        }

        [Test]
        public void DetalleVentaFiada_DeUnaVentaComunOInexistente_EsNull()
        {
            int comun = Venta(Dia.AddHours(9), 500m, _efectivo);

            Assert.That(new VentaNegocio().ObtenerDetalleVentaFiada(comun), Is.Null);
            Assert.That(new VentaNegocio().ObtenerDetalleVentaFiada(int.MaxValue), Is.Null);
        }

        // ---------- Detalle de un cobro ----------

        // Fió 2.400, después pagó 1.000 y más tarde 500: el detalle de cada cobro muestra cómo le quedó la cuenta en ese momento.
        [Test]
        public void ObtenerDetalleCobro_MuestraClienteMetodoYCuantoDebiaAntesYDespues()
        {
            int cliente = CrearCliente();
            Venta(Dia.AddHours(9), 2400m, _fiado, cliente);
            int primero = Cobro(cliente, Dia.AddHours(10), 1000m, _efectivo);
            int segundo = Cobro(cliente, Dia.AddHours(12), 500m, _efectivo);
            Venta(Dia.AddHours(13), 300m, _fiado, cliente);   // un fiado posterior no cambia lo que debía en los cobros anteriores

            DetalleCobroDeuda d1 = new VentaNegocio().ObtenerDetalleCobro(primero);
            DetalleCobroDeuda d2 = new VentaNegocio().ObtenerDetalleCobro(segundo);

            Assert.That(d1.Cliente, Is.EqualTo(NombreDe(cliente)));
            Assert.That(d1.IdCliente, Is.EqualTo(cliente));
            Assert.That(d1.MetodoPago, Is.EqualTo("Efectivo"));
            Assert.That(d1.Monto, Is.EqualTo(1000m));
            Assert.That(d1.Fecha, Is.EqualTo(Dia.AddHours(10)));
            Assert.That(d1.DeudaAntes, Is.EqualTo(2400m));
            Assert.That(d1.DeudaDespues, Is.EqualTo(1400m));
            Assert.That(d1.IdVentaFiada, Is.Null, "fue un pago aparte, no al fiar");

            Assert.That(d2.DeudaAntes, Is.EqualTo(1400m));
            Assert.That(d2.DeudaDespues, Is.EqualTo(900m));
        }

        // Dos cobros en el mismo instante: el orden lo da el número del cobro.
        [Test]
        public void ObtenerDetalleCobro_DosCobrosALaMismaHora_SeOrdenanPorNumero()
        {
            int cliente = CrearCliente();
            Venta(Dia.AddHours(9), 1000m, _fiado, cliente);
            int a = Cobro(cliente, Dia.AddHours(10), 300m, _efectivo);
            int b = Cobro(cliente, Dia.AddHours(10), 200m, _efectivo);

            Assert.That(new VentaNegocio().ObtenerDetalleCobro(a).DeudaAntes, Is.EqualTo(1000m));
            Assert.That(new VentaNegocio().ObtenerDetalleCobro(b).DeudaAntes, Is.EqualTo(700m));
        }

        // El "PAGA AHORA" de Fiar venta: la venta fiada y el cobro quedan con la misma fecha y el detalle lo dice.
        [Test]
        public void ObtenerDetalleCobro_EntregadoAlFiar_IndicaLaVentaFiada()
        {
            int cliente = CrearCliente();
            DateTime momento = Dia.AddHours(16).AddMinutes(20).AddSeconds(5);
            int fiada = Venta(momento, 2400m, _fiado, cliente);
            int cobro = Cobro(cliente, momento, 1000m, _efectivo);

            DetalleCobroDeuda d = new VentaNegocio().ObtenerDetalleCobro(cobro);

            Assert.That(d.IdVentaFiada, Is.EqualTo(fiada));
            Assert.That(d.DeudaAntes, Is.EqualTo(2400m), "la compra fiada en ese momento ya cuenta");
            Assert.That(d.DeudaDespues, Is.EqualTo(1400m));
        }

        // El error que se corrigió: el cobro y una venta con el mismo número. El detalle del cobro es el del cobro.
        [Test]
        public void ObtenerDetalleCobro_NoSeConfundeConLaVentaDeMismoNumero()
        {
            int cliente = CrearCliente();
            Venta(Dia.AddHours(9), 800m, _fiado, cliente);
            int cobro = Cobro(cliente, Dia.AddHours(10), 250m, _efectivo);

            // Con el mismo número hay (o puede haber) una venta de otro monto: no tiene que influir.
            DetalleCobroDeuda d = new VentaNegocio().ObtenerDetalleCobro(cobro);
            Assert.That(d.IdCobro, Is.EqualTo(cobro));
            Assert.That(d.Monto, Is.EqualTo(250m));
            Assert.That(d.DeudaAntes, Is.EqualTo(800m));
        }

        [Test]
        public void ObtenerDetalleCobro_Inexistente_DevuelveNull()
        {
            Assert.That(new VentaNegocio().ObtenerDetalleCobro(-1), Is.Null);
        }
    }
}
