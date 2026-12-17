using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Estas pruebas NO usan el rollback automático de BaseIntegracion: lo que se prueba es justamente el
    // BEGIN / COMMIT / ROLLBACK que hace el propio código de venta, así que tienen que correr con transacciones reales
    // y limpiar a mano (en TearDown) todo lo que crean.
    [TestFixture]
    [NUnit.Framework.Category("Integracion")]
    public class VentaAtomicaIntegracionTests : BaseConexion
    {
        private readonly List<int> _articulos = new List<int>();
        private readonly List<int> _clientes = new List<int>();

        [SetUp]
        public void Preparar()
        {
            _articulos.Clear();
            _clientes.Clear();
            QuitarTriggerDeFalla();
        }

        [TearDown]
        public void Limpiar()
        {
            QuitarTriggerDeFalla();

            foreach (int articulo in _articulos)
            {
                var p = P("@a", articulo);
                Ejecutar(
                    "DECLARE @v TABLE (Id int); " +
                    "INSERT @v SELECT DISTINCT IdVenta FROM Venta_Por_Producto WHERE IdArticulo = @a; " +
                    "DELETE FROM DETALLE_COMPRAS_FIADO WHERE IdVenta IN (SELECT Id FROM @v); " +
                    "DELETE FROM Venta_Por_Producto WHERE IdVenta IN (SELECT Id FROM @v); " +
                    "DELETE FROM Ventas WHERE Id IN (SELECT Id FROM @v); " +
                    "DECLARE @au TABLE (Id int); " +
                    "INSERT @au SELECT DISTINCT IdAuditoria FROM VENTAS_ELIMINADAS_DETALLE WHERE IdArticulo = @a; " +
                    "DELETE FROM VENTAS_ELIMINADAS_DETALLE WHERE IdAuditoria IN (SELECT Id FROM @au); " +
                    "DELETE FROM VENTAS_ELIMINADAS WHERE IdAuditoria IN (SELECT Id FROM @au); " +
                    "DELETE FROM ARTICULOS WHERE Id = @a", p);
            }

            foreach (int cliente in _clientes)
            {
                Ejecutar("DELETE FROM PAGOS_DEUDORES WHERE IdCliente = @c; DELETE FROM Clientes WHERE Id = @c", P("@c", cliente));
            }
        }

        // ---------- Ayudas ----------

        private int NuevoArticulo(string codigo, decimal precio, decimal costo, int stock, string nombre = "Articulo atomico")
        {
            int id = CrearArticulo(codigo, nombre, precio, costo, stock);
            _articulos.Add(id);
            return id;
        }

        private int NuevoCliente()
        {
            int id = CrearCliente();
            _clientes.Add(id);
            return id;
        }

        private static List<Articulos> Unidades(int idArticulo, string codigo, int cantidad)
        {
            return Enumerable.Range(0, cantidad)
                             .Select(_ => new Articulos { Id = idArticulo, codigo = codigo, Nombre = "x" })
                             .ToList();
        }

        private static int CantidadDeVentas()
        {
            return Escalar<int>("SELECT COUNT(*) FROM Ventas");
        }

        private static void QuitarTriggerDeFalla()
        {
            Ejecutar("IF OBJECT_ID('dbo.trg_prueba_falla', 'TR') IS NOT NULL DROP TRIGGER dbo.trg_prueba_falla");
        }

        // ---------- Guardado ----------

        [Test]
        public void RegistrarVentaCompleta_GuardaVentaLineasYDescuentaStock()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int a2 = NuevoArticulo(c2, 50m, 20m, stock: 5);
            int efectivo = IdMetodo("Efectivo");

            var carrito = Unidades(a1, c1, 3).Concat(Unidades(a2, c2, 1)).ToList();
            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(carrito, efectivo, "Efectivo", 350m, 350m);

            Assert.That(r.IdVenta, Is.GreaterThan(0));
            Assert.That(Escalar<decimal>("SELECT Total FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(350m));
            Assert.That(Escalar<int>("SELECT id_metodo FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(efectivo));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(2));
            Assert.That(Escalar<int>("SELECT Cantidad FROM Venta_Por_Producto WHERE IdVenta = @v AND IdArticulo = @a", P("@v", r.IdVenta), P("@a", a1)), Is.EqualTo(3));
            Assert.That(StockDe(c1), Is.EqualTo(7));
            Assert.That(StockDe(c2), Is.EqualTo(4));
            Assert.That(r.Advertencias, Is.Empty);
        }

        [Test]
        public void RegistrarVentaCompleta_ElTicketCoincideConLoQueDespuesSeLeeDeLaBase()
        {
            // Precios con medios centavos para comprobar que el redondeo del ticket es el mismo que el de SQL Server.
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 33.335m, 10m, stock: 10, nombre: "Alfajor");
            int a2 = NuevoArticulo(c2, 12.5m, 5m, stock: 10, nombre: "Gaseosa");
            int debito = IdMetodo("Débito");
            decimal pct = PorcentajeDe("Débito");

            var carrito = Unidades(a1, c1, 3).Concat(Unidades(a2, c2, 2)).ToList();
            decimal subtotal = 3 * 33.335m + 2 * 12.5m;
            decimal total = subtotal + subtotal * pct / 100;

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(carrito, debito, "Débito", subtotal, total);
            List<Venta_Por_Producto> leidas = new Venta_Por_Producto_Negocio().ObtenerDetallePorId(r.IdVenta).OrderBy(l => l.Producto).ToList();
            List<Venta_Por_Producto> delTicket = r.Ticket.venta_Por_Productos.OrderBy(l => l.Producto).ToList();

            Assert.That(r.Ticket.IdVenta, Is.EqualTo(r.IdVenta));
            Assert.That(r.Ticket.total, Is.EqualTo(subtotal));
            Assert.That(r.Ticket.TotalFinal, Is.EqualTo(total));
            Assert.That(r.Ticket.impuestos, Is.EqualTo("Débito"));
            Assert.That(delTicket.Count, Is.EqualTo(leidas.Count));

            for (int i = 0; i < leidas.Count; i++)
            {
                Assert.That(delTicket[i].Producto, Is.EqualTo(leidas[i].Producto));
                Assert.That(delTicket[i].Cantidad, Is.EqualTo(leidas[i].Cantidad));
                Assert.That(delTicket[i].PrecioUnitario, Is.EqualTo(leidas[i].PrecioUnitario), "precio de " + leidas[i].Producto);
                Assert.That(delTicket[i].Recargo, Is.EqualTo(leidas[i].Recargo), "recargo de " + leidas[i].Producto);
                Assert.That(delTicket[i].ImporteLinea, Is.EqualTo(leidas[i].ImporteLinea), "importe de " + leidas[i].Producto);
            }
        }

        [Test]
        public void RegistrarVentaCompleta_SiAlgoFallaAMitad_NoQuedaNadaGuardado()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int efectivo = IdMetodo("Efectivo");
            int ventasAntes = CantidadDeVentas();

            // El primer artículo es válido (se inserta la venta, su línea y se descuenta el stock); el segundo no existe.
            var carrito = Unidades(a1, c1, 2).Concat(Unidades(2000000000, "NO-EXISTE", 1)).ToList();

            Assert.Throws<InvalidOperationException>(() =>
                new VentaNegocio().RegistrarVentaCompleta(carrito, efectivo, "Efectivo", 300m, 300m));

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes), "no debe quedar una venta guardada");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Venta_Por_Producto WHERE IdArticulo = @a", P("@a", a1)), Is.EqualTo(0), "no deben quedar líneas");
            Assert.That(StockDe(c1), Is.EqualTo(10), "el stock no debe haberse descontado");
        }

        [Test]
        public void RegistrarVentaCompleta_ConMetodoDePagoInexistente_NoGuardaNada()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int ventasAntes = CantidadDeVentas();

            Assert.Throws<InvalidOperationException>(() =>
                new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 1), 999999, "Inventado", 100m, 100m));

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_ConEntradasInvalidas_LanzaExcepcionYNoGuardaNada()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int efectivo = IdMetodo("Efectivo");
            int fiado = IdsMetodoPago.Fiado;
            int cliente = NuevoCliente();
            var negocio = new VentaNegocio();
            int ventasAntes = CantidadDeVentas();

            Assert.Throws<ArgumentNullException>(() => negocio.RegistrarVentaCompleta(null, efectivo, "Efectivo", 1m, 1m));
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaCompleta(new List<Articulos>(), efectivo, "Efectivo", 0m, 0m));
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaCompleta(new List<Articulos> { new Articulos { Id = 0, codigo = "x" } }, efectivo, "Efectivo", 1m, 1m));
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), fiado, "FIADO", 100m, 100m), "fiado sin cliente");
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), efectivo, "Efectivo", 100m, 100m, cliente), "cliente sin fiado");

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_SinStockSuficiente_GuardaLaVentaPeroNoDejaStockNegativoYAvisa()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 2);

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 5), IdMetodo("Efectivo"), "Efectivo", 500m, 500m);

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(1), "la venta se registra igual");
            Assert.That(StockDe(c1), Is.EqualTo(2), "el stock no se toca ni queda negativo");
            Assert.That(r.Advertencias.Count, Is.EqualTo(1));
            Assert.That(Escalar<bool>("SELECT StockDescontado FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.False);
        }

        [Test]
        public void RegistrarVentaCompleta_DosCajasVendiendoLaUltimaUnidad_NuncaDejanStockNegativo()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 1);
            int efectivo = IdMetodo("Efectivo");

            ResultadoVenta[] resultados = Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
                Task.Run(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 1), efectivo, "Efectivo", 100m, 100m)))).Result;

            Assert.That(StockDe(c1), Is.EqualTo(0));
            Assert.That(resultados.Sum(x => x.Advertencias.Count), Is.EqualTo(1), "solo una de las dos ventas se quedó sin stock");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Venta_Por_Producto WHERE IdArticulo = @a", P("@a", a1)), Is.EqualTo(2));
        }

        // ---------- Fiado ----------

        [Test]
        public void RegistrarVentaCompleta_Fiado_GuardaElClienteYElDetalleDelDeudor()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente);

            Assert.That(Escalar<int>("SELECT IdCliente FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(cliente));
            Assert.That(Escalar<int>("SELECT id_metodo FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(IdsMetodoPago.Fiado));
            Assert.That(Escalar<string>("SELECT IdProducto FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(c1));
            Assert.That(Escalar<int>("SELECT Cantidad FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(2));
            Assert.That(Escalar<decimal>("SELECT PrecioCostoUnitario FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(60m));
            Assert.That(StockDe(c1), Is.EqualTo(8));
        }

        // Se lleva una gaseosa y unas papas, paga la gaseosa y fía las papas: el stock baja de las dos cosas,
        // a nombre del deudor queda solo lo fiado y lo que paga entra como una venta aparte (con su método de pago).
        [Test]
        public void RegistrarVentaCompleta_FiadoParcial_FiaLasPapasYCobraLaGaseosaEnOtraVenta()
        {
            string cGaseosa = CodigoUnico(), cPapas = CodigoUnico();
            int gaseosa = NuevoArticulo(cGaseosa, 100m, 60m, stock: 10, nombre: "Gaseosa");
            int papas = NuevoArticulo(cPapas, 50m, 20m, stock: 10, nombre: "Papas");
            int cliente = NuevoCliente();
            int efectivo = IdMetodo("Efectivo");
            var carrito = Unidades(gaseosa, cGaseosa, 1).Concat(Unidades(papas, cPapas, 3)).ToList();

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(carrito, IdsMetodoPago.Fiado, "FIADO", 150m, 150m, cliente,
                new Dictionary<int, int> { { gaseosa, 0 }, { papas, 3 } },
                new PagoInmediato { IdMetodo = efectivo, NombreMetodo = "Efectivo", SubtotalSinRecargo = 100m, Total = 100m });

            // La venta fiada: solo las papas
            Assert.That(Escalar<decimal>("SELECT Total FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(150m), "la deuda es solo lo fiado");
            Assert.That(Escalar<int>("SELECT IdCliente FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(cliente));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(1), "la gaseosa pagada no queda en la cuenta");
            Assert.That(Escalar<string>("SELECT IdProducto FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(cPapas));
            Assert.That(Escalar<int>("SELECT Cantidad FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(3));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(1));

            // La venta de lo que pagó: la gaseosa, en efectivo, sin cliente y sin detalle de deudor
            Assert.That(r.IdVentaPagoInmediato, Is.Not.Null);
            int pagada = r.IdVentaPagoInmediato.Value;
            Assert.That(pagada, Is.Not.EqualTo(r.IdVenta));
            Assert.That(Escalar<decimal>("SELECT Total FROM Ventas WHERE Id = @v", P("@v", pagada)), Is.EqualTo(100m));
            Assert.That(Escalar<int>("SELECT id_metodo FROM Ventas WHERE Id = @v", P("@v", pagada)), Is.EqualTo(efectivo));
            Assert.That(Escalar<object>("SELECT IdCliente FROM Ventas WHERE Id = @v", P("@v", pagada)), Is.Null);
            Assert.That(Escalar<string>("SELECT Producto FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", pagada)), Is.EqualTo("Gaseosa"));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", pagada)), Is.EqualTo(0));
            Assert.That(r.TicketPagoInmediato.IdVenta, Is.EqualTo(pagada));
            Assert.That(r.TicketPagoInmediato.venta_Por_Productos.Count, Is.EqualTo(1));

            Assert.That(StockDe(cGaseosa), Is.EqualTo(9), "se lleva la gaseosa: baja el stock aunque la pague");
            Assert.That(StockDe(cPapas), Is.EqualTo(7));

            // En el historial, el detalle de la venta fiada muestra lo que pagó aparte.
            DetalleVentaFiada fiado = new VentaNegocio().ObtenerDetalleVentaFiada(r.IdVenta);
            Assert.That(fiado.EsPagoParcial, Is.True);
            Assert.That(fiado.IdVentaPagadaAparte, Is.EqualTo(pagada));
            Assert.That(fiado.TotalPagadoAparte, Is.EqualTo(100m));
            Assert.That(fiado.MetodoPagadoAparte, Is.EqualTo("Efectivo"));
            Assert.That(fiado.TotalDeLaCompra, Is.EqualTo(250m));
            Assert.That(fiado.SeSumoALaDeuda, Is.EqualTo(150m));
            Assert.That(fiado.IdCobro, Is.Null);
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoParcialDeUnaLinea_FiaSoloEsasUnidadesYCobraElResto()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 3), IdsMetodoPago.Fiado, "FIADO", 100m, 100m, cliente,
                new Dictionary<int, int> { { a1, 1 } },
                new PagoInmediato { IdMetodo = IdMetodo("Efectivo"), NombreMetodo = "Efectivo", SubtotalSinRecargo = 200m, Total = 200m });

            Assert.That(Escalar<int>("SELECT Cantidad FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(1));
            Assert.That(Escalar<int>("SELECT Cantidad FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(1));
            Assert.That(Escalar<int>("SELECT Cantidad FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVentaPagoInmediato)), Is.EqualTo(2));
            Assert.That(StockDe(c1), Is.EqualTo(7), "se descuentan las 3 unidades que se lleva");
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoParcialCobradoConTarjeta_LaPlataQuedaEnEseMetodo()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int a2 = NuevoArticulo(c2, 50m, 20m, stock: 10);
            int cliente = NuevoCliente();
            int debito = IdMetodo("Débito");

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 1).Concat(Unidades(a2, c2, 1)).ToList(),
                IdsMetodoPago.Fiado, "FIADO", 50m, 50m, cliente,
                new Dictionary<int, int> { { a1, 0 }, { a2, 1 } },
                new PagoInmediato { IdMetodo = debito, NombreMetodo = "Débito", SubtotalSinRecargo = 100m, Total = 100m });

            Assert.That(Escalar<int>("SELECT id_metodo FROM Ventas WHERE Id = @v", P("@v", r.IdVentaPagoInmediato)), Is.EqualTo(debito));
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoParcialSinIndicarComoPaga_NoGuardaNada()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int a2 = NuevoArticulo(c2, 50m, 20m, stock: 10);
            int cliente = NuevoCliente();
            int ventasAntes = Escalar<int>("SELECT COUNT(*) FROM Ventas");

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(
                Unidades(a1, c1, 1).Concat(Unidades(a2, c2, 1)).ToList(), IdsMetodoPago.Fiado, "FIADO", 50m, 50m, cliente,
                new Dictionary<int, int> { { a1, 0 }, { a2, 1 } }));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas"), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_PagoInmediatoSiSeFiaTodo_Falla()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(
                Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente,
                new Dictionary<int, int> { { a1, 2 } },
                new PagoInmediato { IdMetodo = IdMetodo("Efectivo"), NombreMetodo = "Efectivo", Total = 0m }));
        }

        [Test]
        public void RegistrarVentaCompleta_LoQueSePagaNoPuedeSerConFiado()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int a2 = NuevoArticulo(c2, 50m, 20m, stock: 10);
            int cliente = NuevoCliente();

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(
                Unidades(a1, c1, 1).Concat(Unidades(a2, c2, 1)).ToList(), IdsMetodoPago.Fiado, "FIADO", 50m, 50m, cliente,
                new Dictionary<int, int> { { a1, 0 }, { a2, 1 } },
                new PagoInmediato { IdMetodo = IdsMetodoPago.Fiado, NombreMetodo = "FIADO", Total = 100m }));
        }

        [Test]
        public void RegistrarVentaCompleta_SiFallaLaVentaPagada_NoQuedaNiLaDeudaNiElStock()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int a2 = NuevoArticulo(c2, 50m, 20m, stock: 10);
            int cliente = NuevoCliente();
            int ventasAntes = Escalar<int>("SELECT COUNT(*) FROM Ventas");

            // Método de pago que no existe: la segunda venta falla y la primera (la deuda) se deshace.
            Assert.Throws<InvalidOperationException>(() => new VentaNegocio().RegistrarVentaCompleta(
                Unidades(a1, c1, 1).Concat(Unidades(a2, c2, 1)).ToList(), IdsMetodoPago.Fiado, "FIADO", 50m, 50m, cliente,
                new Dictionary<int, int> { { a1, 0 }, { a2, 1 } },
                new PagoInmediato { IdMetodo = 987654, NombreMetodo = "Inexistente", Total = 100m }));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas"), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c1), Is.EqualTo(10));
            Assert.That(StockDe(c2), Is.EqualTo(10));
        }

        // ---------- Fiado con pago a cuenta ("PAGA AHORA") ----------

        // Se lleva 3 x $ 800 = $ 2.400 y entrega $ 1.000 en efectivo: toda la compra queda fiada, el pago entra como cobro
        // de su deuda (misma fecha que la venta) y la deuda sube solo $ 1.400.
        [Test]
        public void RegistrarVentaCompleta_FiadoConPagoACuenta_FiaTodaLaCompraYRegistraElPago()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 800m, 500m, stock: 10);
            int cliente = NuevoCliente();
            int efectivo = IdMetodo("Efectivo");

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 3), IdsMetodoPago.Fiado, "FIADO", 2400m, 2400m, cliente,
                pagoACuenta: new PagoACuenta { IdMetodo = efectivo, NombreMetodo = "Efectivo", Monto = 1000m });

            Assert.That(Escalar<decimal>("SELECT Total FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(2400m), "se fía toda la compra");
            Assert.That(Escalar<int>("SELECT id_metodo FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(IdsMetodoPago.Fiado));
            Assert.That(Escalar<int>("SELECT Cantidad FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(3));
            Assert.That(r.IdVentaPagoInmediato, Is.Null, "no se arma una venta aparte");

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(1));
            Assert.That(Escalar<decimal>("SELECT Monto FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(1000m));
            Assert.That(Escalar<int>("SELECT IdMetodoPago FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(efectivo));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES P JOIN Ventas V ON V.IdCliente = P.IdCliente AND V.Fecha = P.Fecha WHERE V.Id = @v",
                P("@v", r.IdVenta)), Is.EqualTo(1), "el pago queda con la misma fecha que la venta");

            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(1400m), "a la deuda se le suma solo lo que falta pagar");
            Assert.That(StockDe(c1), Is.EqualTo(7));

            // En el historial, el detalle de ese cobro dice que se entregó al fiar esta venta.
            int idCobro = Escalar<int>("SELECT Id FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente));
            DetalleCobroDeuda detalle = new VentaNegocio().ObtenerDetalleCobro(idCobro);
            Assert.That(detalle.IdVentaFiada, Is.EqualTo(r.IdVenta));
            Assert.That(detalle.DeudaAntes, Is.EqualTo(2400m));
            Assert.That(detalle.DeudaDespues, Is.EqualTo(1400m));

            // Y el de la venta fiada dice que fue un pago parcial: entregó 1.000 y se fiaron 1.400.
            DetalleVentaFiada fiado = new VentaNegocio().ObtenerDetalleVentaFiada(r.IdVenta);
            Assert.That(fiado.EsPagoParcial, Is.True);
            Assert.That(fiado.IdCobro, Is.EqualTo(idCobro));
            Assert.That(fiado.PagoEnElMomento, Is.EqualTo(1000m));
            Assert.That(fiado.MetodoPagoEnElMomento, Is.EqualTo("Efectivo"));
            Assert.That(fiado.SeSumoALaDeuda, Is.EqualTo(1400m));
            Assert.That(fiado.DeudaAntes, Is.EqualTo(0m));
            Assert.That(fiado.DeudaDespues, Is.EqualTo(1400m));
            Assert.That(fiado.IdVentaPagadaAparte, Is.Null);

            // En la lista del historial, ese cobro figura como "Entregado al fiar" (no como un cobro de deuda vieja).
            DateTime dia = Escalar<DateTime>("SELECT Fecha FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)).Date;
            Ventas fila = new VentaNegocio().FiltrarFecha(dia).Single(v => v.EsCobroDeuda && v.Id == idCobro);
            Assert.That(fila.Tipo, Is.EqualTo(Ventas.TipoEntregadoAlFiar));
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoConPagoACuentaConTarjeta_ElCobroQuedaEnEseMetodo()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();
            int debito = IdMetodo("Débito");

            new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente,
                pagoACuenta: new PagoACuenta { IdMetodo = debito, NombreMetodo = "Débito", Monto = 50.5m });

            Assert.That(Escalar<int>("SELECT IdMetodoPago FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(debito));
            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(149.5m));
        }

        private static IEnumerable<TestCaseData> PagosACuentaInvalidos()
        {
            yield return new TestCaseData(200m, false).SetName("PagoACuenta_IgualAlTotal_NoGuardaNada");
            yield return new TestCaseData(250m, false).SetName("PagoACuenta_MayorAlTotal_NoGuardaNada");
            yield return new TestCaseData(0m, false).SetName("PagoACuenta_Cero_NoGuardaNada");
            yield return new TestCaseData(-10m, false).SetName("PagoACuenta_Negativo_NoGuardaNada");
            yield return new TestCaseData(10.005m, false).SetName("PagoACuenta_ConTresDecimales_NoGuardaNada");
            yield return new TestCaseData(50m, true).SetName("PagoACuenta_ConMetodoFiado_NoGuardaNada");
        }

        [TestCaseSource(nameof(PagosACuentaInvalidos))]
        public void RegistrarVentaCompleta_PagoACuentaInvalido_NoGuardaNada(decimal monto, bool conFiado)
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();
            int ventasAntes = CantidadDeVentas();
            int metodo = conFiado ? IdsMetodoPago.Fiado : IdMetodo("Efectivo");

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente,
                pagoACuenta: new PagoACuenta { IdMetodo = metodo, NombreMetodo = "x", Monto = monto }));

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(0));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_PagoACuentaEnUnaVentaQueNoEsFiado_Falla()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int efectivo = IdMetodo("Efectivo");

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 1), efectivo, "Efectivo", 100m, 100m,
                pagoACuenta: new PagoACuenta { IdMetodo = efectivo, NombreMetodo = "Efectivo", Monto = 50m }));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_PagoACuentaJuntoConFiadoParcial_Falla()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int a2 = NuevoArticulo(c2, 50m, 20m, stock: 10);
            int cliente = NuevoCliente();
            int efectivo = IdMetodo("Efectivo");

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(
                Unidades(a1, c1, 1).Concat(Unidades(a2, c2, 1)).ToList(), IdsMetodoPago.Fiado, "FIADO", 50m, 50m, cliente,
                new Dictionary<int, int> { { a1, 0 }, { a2, 1 } },
                new PagoInmediato { IdMetodo = efectivo, NombreMetodo = "Efectivo", SubtotalSinRecargo = 100m, Total = 100m },
                new PagoACuenta { IdMetodo = efectivo, NombreMetodo = "Efectivo", Monto = 10m }));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(0));
        }

        // El pago a cuenta va en la misma transacción que la venta fiada: si el método no existe, no queda ni la deuda.
        [Test]
        public void RegistrarVentaCompleta_PagoACuentaConMetodoInexistente_NoQuedaNiLaDeudaNiElStock()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();
            int ventasAntes = CantidadDeVentas();

            Assert.Throws<InvalidOperationException>(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente,
                pagoACuenta: new PagoACuenta { IdMetodo = 987654, NombreMetodo = "Inexistente", Monto = 50m }));

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(0));
            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(0m));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoIndicandoTodasLasUnidades_EsIgualAFiarTodo()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();

            ResultadoVenta r = new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente,
                new Dictionary<int, int> { { a1, 2 } });

            Assert.That(Escalar<int>("SELECT Cantidad FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(2));
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoSinNingunaUnidad_NoGuardaNada()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();
            int ventasAntes = Escalar<int>("SELECT COUNT(*) FROM Ventas");

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente,
                new Dictionary<int, int> { { a1, 0 } }));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas"), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoConMasUnidadesDeLasQueSeLleva_NoGuardaNada()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 300m, cliente,
                new Dictionary<int, int> { { a1, 3 } }));

            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaCompleta_FiadoDeUnProductoQueNoEstaEnLaVenta_NoGuardaNada()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 1), IdsMetodoPago.Fiado, "FIADO", 100m, 100m, cliente,
                new Dictionary<int, int> { { a1 + 999999, 1 } }));
        }

        [Test]
        public void RegistrarVentaCompleta_CantidadesAFiarEnUnaVentaQueNoEsFiado_Falla()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);

            Assert.Throws<ArgumentException>(() => new VentaNegocio().RegistrarVentaCompleta(Unidades(a1, c1, 1), IdMetodo("Efectivo"), "Efectivo", 100m, 100m, null,
                new Dictionary<int, int> { { a1, 1 } }));
        }

        // ---------- Eliminación con auditoría ----------

        // Borrar una venta fiada con "PAGA AHORA" anula también lo que el cliente entregó al fiarla (era parte de esa compra):
        // si quedara, figuraría como un pago de deuda y le bajaría la deuda por una compra que ya no existe. Queda en la
        // constancia y en "Ver eliminadas". Un pago de deuda del mismo cliente hecho en otro momento no se toca.
        [Test]
        public void EliminarVentaFiadaConPagoAlFiar_AnulaTambienLoEntregado()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 800m, 500m, stock: 10);
            int cliente = NuevoCliente();
            int mercadoPago = IdMetodo("Mercado Pago");
            var negocio = new VentaNegocio();

            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 3), IdsMetodoPago.Fiado, "FIADO", 2400m, 2400m, cliente,
                pagoACuenta: new PagoACuenta { IdMetodo = mercadoPago, NombreMetodo = "Mercado Pago", Monto = 1000m });
            DateTime fecha = Escalar<DateTime>("SELECT Fecha FROM Ventas WHERE Id = @v", P("@v", venta.IdVenta));
            int otroPago = Insertar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago) VALUES (@c, @f, 300, @m)",
                                    P("@c", cliente), P("@f", fecha.AddMinutes(30)), P("@m", IdMetodo("Efectivo")));

            ResultadoEliminacion r = negocio.EliminarVentaConAuditoria(venta.IdVenta, "cargada al cliente equivocado", "Marta Gómez");

            Assert.That(r.EntregadoAlFiarAnulado, Is.EqualTo(1000m));
            Assert.That(r.MediosEntregadoAlFiar, Is.EqualTo("Mercado Pago"));
            Assert.That(r.UnidadesRepuestas, Is.EqualTo(3));
            Assert.That(StockDe(c1), Is.EqualTo(10));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE IdCliente = @c AND Fecha = @f", P("@c", cliente), P("@f", fecha)), Is.EqualTo(0),
                        "lo entregado al fiar se anuló");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE Id = @p", P("@p", otroPago)), Is.EqualTo(1), "el pago de otro momento queda");
            Assert.That(new ClienteNegocio().ObtenerDeudaActual(cliente), Is.EqualTo(-300m), "solo cuenta el pago de otro momento (queda a favor)");

            // Constancia: la parte de la venta (FIADO 2.400) y, aparte, lo entregado al fiar.
            Assert.That(Escalar<decimal>("SELECT Total FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a AND Orden = 1", P("@a", r.IdAuditoria)), Is.EqualTo(2400m));
            Assert.That(Escalar<string>("SELECT MetodoPago FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a AND Orden = @o",
                        P("@a", r.IdAuditoria), P("@o", VentaNegocio.OrdenEntregadoAlFiar)), Is.EqualTo("Entregado al fiar: Mercado Pago"));
            Assert.That(Escalar<decimal>("SELECT Total FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a AND Orden = @o",
                        P("@a", r.IdAuditoria), P("@o", VentaNegocio.OrdenEntregadoAlFiar)), Is.EqualTo(1000m));

            System.Data.DataRow fila = negocio.ListarVentasEliminadas().Select("IdVenta = " + venta.IdVenta).Single();
            Assert.That(Convert.ToDecimal(fila["EntregadoAlFiar"]), Is.EqualTo(1000m), "\"Ver eliminadas\" muestra lo devuelto");
        }

        [Test]
        public void EliminarVentaFiadaSinPagoAlFiar_NoAnulaNingunPago()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 800m, 500m, stock: 10);
            int cliente = NuevoCliente();
            var negocio = new VentaNegocio();

            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), IdsMetodoPago.Fiado, "FIADO", 800m, 800m, cliente);
            DateTime fecha = Escalar<DateTime>("SELECT Fecha FROM Ventas WHERE Id = @v", P("@v", venta.IdVenta));
            Insertar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago) VALUES (@c, @f, 200, @m)",
                     P("@c", cliente), P("@f", fecha.AddSeconds(-5)), P("@m", IdMetodo("Efectivo")));

            ResultadoEliminacion r = negocio.EliminarVentaConAuditoria(venta.IdVenta, "error de carga", "Marta Gómez");

            Assert.That(r.EntregadoAlFiarAnulado, Is.EqualTo(0m));
            Assert.That(r.MediosEntregadoAlFiar, Is.Null);
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_DEUDORES WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(1));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a AND Orden >= @o",
                        P("@a", r.IdAuditoria), P("@o", VentaNegocio.OrdenEntregadoAlFiar)), Is.EqualTo(0));
        }

        [Test]
        public void EliminarVentaConAuditoria_BorraDevuelveElStockYDejaConstancia()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10, nombre: "Producto uno");
            int a2 = NuevoArticulo(c2, 50m, 20m, stock: 5, nombre: "Producto dos");
            var negocio = new VentaNegocio();

            var carrito = Unidades(a1, c1, 3).Concat(Unidades(a2, c2, 1)).ToList();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(carrito, IdMetodo("Efectivo"), "Efectivo", 350m, 350m);
            Assert.That(StockDe(c1), Is.EqualTo(7));

            ResultadoEliminacion r = negocio.EliminarVentaConAuditoria(venta.IdVenta, "  error de carga  ", "  Marta Gómez  ", "TIENDA\\cajero1", "CAJA-02");

            Assert.That(r.UnidadesRepuestas, Is.EqualTo(4));
            Assert.That(StockDe(c1), Is.EqualTo(10), "volvió el stock");
            Assert.That(StockDe(c2), Is.EqualTo(5));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas WHERE Id = @v", P("@v", venta.IdVenta)), Is.EqualTo(0));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", venta.IdVenta)), Is.EqualTo(0));

            // Constancia: quién, cuándo, por qué, y una copia de la venta
            Assert.That(Escalar<string>("SELECT Usuario FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo("TIENDA\\cajero1"));
            Assert.That(Escalar<string>("SELECT Equipo FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo("CAJA-02"));
            Assert.That(Escalar<string>("SELECT Responsable FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo("Marta Gómez"), "queda el nombre que escribió quien eliminó (sin espacios sobrantes)");
            Assert.That(Escalar<string>("SELECT Motivo FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo("error de carga"));
            Assert.That(Escalar<int>("SELECT IdVenta FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo(venta.IdVenta));
            Assert.That(Escalar<decimal>("SELECT Total FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo(350m));
            Assert.That(Escalar<string>("SELECT MetodoPago FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo("Efectivo"));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS_DETALLE WHERE IdAuditoria = @a AND StockRepuesto = 1", P("@a", r.IdAuditoria)), Is.EqualTo(2));
            Assert.That(Escalar<DateTime>("SELECT FechaEliminacion FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)),
                        Is.EqualTo(DateTime.Now).Within(TimeSpan.FromMinutes(2)));
        }

        [Test]
        public void EliminarVentaConAuditoria_SinUsuarioUsaElDeWindows()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), IdMetodo("Efectivo"), "Efectivo", 100m, 100m);

            ResultadoEliminacion r = negocio.EliminarVentaConAuditoria(venta.IdVenta, "prueba", "Pedro");

            Assert.That(Escalar<string>("SELECT Usuario FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)),
                        Is.EqualTo(Environment.UserDomainName + "\\" + Environment.UserName));
            Assert.That(Escalar<string>("SELECT Equipo FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)),
                        Is.EqualTo(Environment.MachineName));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("A")]
        [TestCase("12")]
        [TestCase("..")]
        public void EliminarVentaConAuditoria_SinNombreDeQuienElimina_NoBorraNada(string responsable)
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), IdMetodo("Efectivo"), "Efectivo", 100m, 100m);
            int constanciasAntes = Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS");

            Assert.Throws<ArgumentException>(() => negocio.EliminarVentaConAuditoria(venta.IdVenta, "un motivo valido", responsable));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas WHERE Id = @v", P("@v", venta.IdVenta)), Is.EqualTo(1), "la venta sigue");
            Assert.That(StockDe(c1), Is.EqualTo(9), "el stock no se tocó");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS"), Is.EqualTo(constanciasAntes), "no quedó constancia");
        }

        [Test]
        public void EliminarVentaConAuditoria_ElNombreMuyLargoSeRecortaA100()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), IdMetodo("Efectivo"), "Efectivo", 100m, 100m);

            ResultadoEliminacion r = negocio.EliminarVentaConAuditoria(venta.IdVenta, "nombre largo", new string('N', 150));

            Assert.That(Escalar<string>("SELECT Responsable FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)).Length, Is.EqualTo(100));
        }

        [TestCase(null, false)]
        [TestCase("", false)]
        [TestCase("  ", false)]
        [TestCase("J", false)]
        [TestCase("12", false)]
        [TestCase("Jo", true)]
        [TestCase("  Ana  ", true)]
        [TestCase("María José", true)]
        public void ElNombreDeQuienEliminaExigeLetras(string nombre, bool esperado)
        {
            Assert.That(VentaNegocio.NombreResponsableEsValido(nombre), Is.EqualTo(esperado));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("ab")]
        public void EliminarVentaConAuditoria_SinMotivo_NoBorraNada(string motivo)
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), IdMetodo("Efectivo"), "Efectivo", 100m, 100m);

            Assert.Throws<ArgumentException>(() => negocio.EliminarVentaConAuditoria(venta.IdVenta, motivo, "Pedro"));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas WHERE Id = @v", P("@v", venta.IdVenta)), Is.EqualTo(1));
            Assert.That(StockDe(c1), Is.EqualTo(9));
        }

        [Test]
        public void EliminarVentaConAuditoria_VentaInexistente_LanzaExcepcionYNoDejaConstancia()
        {
            int antes = Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS");

            Assert.Throws<InvalidOperationException>(() => new VentaNegocio().EliminarVentaConAuditoria(2000000000, "no existe", "Pedro"));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS"), Is.EqualTo(antes));
        }

        [Test]
        public void EliminarVentaConAuditoria_NoSePuedeEliminarDosVeces()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 2), IdMetodo("Efectivo"), "Efectivo", 200m, 200m);

            negocio.EliminarVentaConAuditoria(venta.IdVenta, "primera vez", "Pedro");
            Assert.Throws<InvalidOperationException>(() => negocio.EliminarVentaConAuditoria(venta.IdVenta, "segunda vez", "Pedro"));

            Assert.That(StockDe(c1), Is.EqualTo(10), "el stock se devuelve una sola vez");
        }

        [Test]
        public void EliminarVentaConAuditoria_SiFallaLaConstancia_NoSeBorraNiSeTocaElStock()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 3), IdMetodo("Efectivo"), "Efectivo", 300m, 300m);
            int constanciasAntes = Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS");

            // Falla simulada DESPUÉS de haber devuelto el stock de la línea: todo lo anterior tiene que deshacerse.
            Ejecutar("CREATE TRIGGER dbo.trg_prueba_falla ON dbo.VENTAS_ELIMINADAS_DETALLE AFTER INSERT AS BEGIN THROW 50001, 'falla simulada', 1; END");

            Assert.Throws<SqlException>(() => negocio.EliminarVentaConAuditoria(venta.IdVenta, "esto va a fallar", "Pedro"));
            QuitarTriggerDeFalla();

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas WHERE Id = @v", P("@v", venta.IdVenta)), Is.EqualTo(1), "la venta sigue");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", venta.IdVenta)), Is.EqualTo(1), "sus líneas siguen");
            Assert.That(StockDe(c1), Is.EqualTo(7), "el stock no se devolvió a medias");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS"), Is.EqualTo(constanciasAntes), "no quedó constancia de algo que no pasó");
        }

        [Test]
        public void EliminarVentaConAuditoria_SiLaVentaNoHabiaDescontadoStock_NoLoInventaAlDevolver()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 2);
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 5), IdMetodo("Efectivo"), "Efectivo", 500m, 500m);
            Assert.That(StockDe(c1), Is.EqualTo(2));

            ResultadoEliminacion r = negocio.EliminarVentaConAuditoria(venta.IdVenta, "venta sin stock", "Pedro");

            Assert.That(r.UnidadesRepuestas, Is.EqualTo(0));
            Assert.That(StockDe(c1), Is.EqualTo(2), "no se devuelve un stock que nunca se descontó");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS_DETALLE WHERE IdAuditoria = @a AND StockRepuesto = 0", P("@a", r.IdAuditoria)), Is.EqualTo(1));
        }

        [Test]
        public void EliminarVentaConAuditoria_Fiado_QuitaLaDeudaYGuardaElCliente()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 2), IdsMetodoPago.Fiado, "FIADO", 200m, 200m, cliente);

            ResultadoEliminacion r = negocio.EliminarVentaConAuditoria(venta.IdVenta, "el cliente no se llevó nada", "Pedro");

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM DETALLE_COMPRAS_FIADO WHERE IdVenta = @v", P("@v", venta.IdVenta)), Is.EqualTo(0));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas WHERE IdCliente = @c", P("@c", cliente)), Is.EqualTo(0));
            Assert.That(Escalar<int>("SELECT IdCliente FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", r.IdAuditoria)), Is.EqualTo(cliente));
            Assert.That(StockDe(c1), Is.EqualTo(10));
        }

        [Test]
        public void ListarVentasEliminadas_MuestraLaVentaBorradaPrimero()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10, nombre: "Galletitas");
            var negocio = new VentaNegocio();
            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 2), IdMetodo("Efectivo"), "Efectivo", 200m, 200m);
            negocio.EliminarVentaConAuditoria(venta.IdVenta, "listado de prueba", "Ana Pérez", "TIENDA\\ana", "CAJA-01");

            System.Data.DataTable tabla = negocio.ListarVentasEliminadas(5);

            Assert.That(tabla.Rows.Count, Is.GreaterThan(0));
            System.Data.DataRow primera = tabla.Rows[0];
            Assert.That(primera["IdVenta"], Is.EqualTo(venta.IdVenta));
            Assert.That(primera["Usuario"], Is.EqualTo("TIENDA\\ana"));
            Assert.That(primera["Responsable"], Is.EqualTo("Ana Pérez"));
            Assert.That(primera["Motivo"], Is.EqualTo("listado de prueba"));
            Assert.That(Convert.ToInt32(primera["UnidadesRepuestas"]), Is.EqualTo(2));
            Assert.That((string)primera["Productos"], Does.Contain("2 x Galletitas"));
        }

        // ---------- Cobros de deudores mezclados con ventas ----------

        [Test]
        public void FiltrarFecha_MarcaLosCobrosDeDeudoresParaQueNoSeBorrenComoVentas()
        {
            string c1 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, 60m, stock: 10);
            int cliente = NuevoCliente();
            var negocio = new VentaNegocio();

            ResultadoVenta venta = negocio.RegistrarVentaCompleta(Unidades(a1, c1, 1), IdMetodo("Efectivo"), "Efectivo", 100m, 100m);
            Ejecutar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, Observaciones, IdMetodoPago) VALUES (@c, GETDATE(), 4321.09, 'prueba', @m)",
                     P("@c", cliente), P("@m", IdMetodo("Efectivo")));

            List<Ventas> hoy = negocio.FiltrarFecha(DateTime.Today);

            Assert.That(hoy.Single(v => v.Id == venta.IdVenta && !v.EsCobroDeuda).Total, Is.EqualTo(100m));
            Assert.That(hoy.Any(v => v.Total == 4321.09m && v.EsCobroDeuda), Is.True, "el cobro viene marcado");
        }
    }
}
