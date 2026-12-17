using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Pago mixto guardado de verdad: RegistrarVentaMixta hace su propio BEGIN / COMMIT / ROLLBACK, así que estas pruebas
    // (igual que VentaAtomicaIntegracionTests) corren con transacciones reales y limpian a mano en TearDown lo que crean.
    [TestFixture]
    [NUnit.Framework.Category("Integracion")]
    public class PagoMixtoIntegracionTests : BaseConexion
    {
        private readonly List<int> _articulos = new List<int>();
        private int _efectivo, _mercadoPago, _debito;

        [SetUp]
        public void Preparar()
        {
            _articulos.Clear();
            _efectivo = IdMetodo("Efectivo");
            _mercadoPago = IdMetodo("Mercado Pago");
            _debito = IdMetodo("Débito");
        }

        [TearDown]
        public void Limpiar()
        {
            // PagosVenta se borra en cascada con Ventas; VENTAS_ELIMINADAS_PAGOS, con VENTAS_ELIMINADAS.
            foreach (int articulo in _articulos)
            {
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
                    "DELETE FROM ARTICULOS WHERE Id = @a", P("@a", articulo));
            }
        }

        // ---------- Ayudas ----------

        private int NuevoArticulo(string codigo, decimal precio, int stock, string nombre = "Articulo mixto")
        {
            int id = CrearArticulo(codigo, nombre, precio, precio / 2, stock);
            _articulos.Add(id);
            return id;
        }

        private static List<Articulos> Unidades(int idArticulo, string codigo, int cantidad)
        {
            return Enumerable.Range(0, cantidad).Select(_ => new Articulos { Id = idArticulo, codigo = codigo, Nombre = "x" }).ToList();
        }

        private static PagoSolicitado Pago(int idMetodo, decimal montoBase)
        {
            // Porcentaje y nombre a propósito "falsos": el guardado los vuelve a leer de la base.
            return new PagoSolicitado { IdMetodo = idMetodo, MontoBase = montoBase, Porcentaje = 99m, Metodo = "lo que diga la pantalla" };
        }

        private static int CantidadDeVentas() { return Escalar<int>("SELECT COUNT(*) FROM Ventas"); }

        private static int CantidadDePagos() { return Escalar<int>("SELECT COUNT(*) FROM PagosVenta"); }

        // Carrito de 350 (3 x 100 + 1 x 50) pagado 150 en efectivo y 200 con Mercado Pago.
        private ResultadoVenta VentaDePrueba(out string c1, out string c2)
        {
            c1 = CodigoUnico(); c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, 100m, stock: 10);
            int a2 = NuevoArticulo(c2, 50m, stock: 5);
            var carrito = Unidades(a1, c1, 3).Concat(Unidades(a2, c2, 1)).ToList();

            return new VentaNegocio().RegistrarVentaMixta(carrito, new[] { Pago(_efectivo, 150m), Pago(_mercadoPago, 200m) });
        }

        // ---------- Guardado ----------

        [Test]
        public void RegistrarVentaMixta_GuardaUnaFilaPorMedioConSuRecargo()
        {
            decimal pctMp = PorcentajeDe("Mercado Pago");
            decimal recargoMp = CalculadoraPagos.Recargo(200m, pctMp);

            ResultadoVenta r = VentaDePrueba(out _, out _);

            var filas = new List<object[]>();
            using (var cn = new System.Data.SqlClient.SqlConnection(Cadena))
            using (var cmd = new System.Data.SqlClient.SqlCommand(
                "SELECT Orden, id_metodo, MontoBase, Porcentaje, Recargo, Total FROM PagosVenta WHERE IdVenta = @v ORDER BY Orden", cn))
            {
                cmd.Parameters.AddWithValue("@v", r.IdVenta);
                cn.Open();
                using (var lector = cmd.ExecuteReader())
                    while (lector.Read()) { var f = new object[6]; lector.GetValues(f); filas.Add(f); }
            }

            Assert.That(filas.Count, Is.EqualTo(2));
            Assert.That(filas[0], Is.EqualTo(new object[] { (byte)1, _efectivo, 150m, 0m, 0m, 150m }));
            Assert.That(filas[1], Is.EqualTo(new object[] { (byte)2, _mercadoPago, 200m, pctMp, recargoMp, 200m + recargoMp }),
                        "el porcentaje sale de la base, no de lo que mandó la pantalla");
        }

        [Test]
        public void RegistrarVentaMixta_TotalEsLaSumaDeLasPartesYElMedioPrincipalEsElDeMayorImporte()
        {
            decimal recargoMp = CalculadoraPagos.Recargo(200m, PorcentajeDe("Mercado Pago"));

            ResultadoVenta r = VentaDePrueba(out _, out _);

            Assert.That(Escalar<decimal>("SELECT Total FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(350m + recargoMp));
            Assert.That(Escalar<decimal>("SELECT SUM(Total) FROM PagosVenta WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(350m + recargoMp));
            Assert.That(Escalar<int>("SELECT id_metodo FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(_mercadoPago));
            Assert.That(Escalar<int>("SELECT IdCliente FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(0), "sin cliente (NULL)");
        }

        [Test]
        public void RegistrarVentaMixta_GuardaLasLineasSinRecargoYDescuentaElStock()
        {
            string c1, c2;
            ResultadoVenta r = VentaDePrueba(out c1, out c2);

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(2));
            Assert.That(Escalar<decimal>("SELECT SUM(ImporteLinea) FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(350m));
            Assert.That(StockDe(c1), Is.EqualTo(7));
            Assert.That(StockDe(c2), Is.EqualTo(4));
            Assert.That(r.Advertencias, Is.Empty);

            // El detalle que se ve en el historial: las líneas sin recargo (el recargo está en cada pago)
            List<Venta_Por_Producto> detalle = new Venta_Por_Producto_Negocio().ObtenerDetallePorId(r.IdVenta);
            Assert.That(detalle.All(l => l.Recargo == 0m), Is.True);
            Assert.That(detalle.Sum(l => l.ImporteLinea), Is.EqualTo(350m));
        }

        [Test]
        public void RegistrarVentaMixta_ElTicketListaCadaPagoConLoMismoQueSeGuardo()
        {
            decimal recargoMp = CalculadoraPagos.Recargo(200m, PorcentajeDe("Mercado Pago"));

            ResultadoVenta r = VentaDePrueba(out _, out _);
            List<PagoVenta> leidos = new Venta_Por_Producto_Negocio().ObtenerPagosDeVenta(r.IdVenta);

            Assert.That(r.Ticket.IdVenta, Is.EqualTo(r.IdVenta));
            Assert.That(r.Ticket.EsPagoMixto, Is.True);
            Assert.That(r.Ticket.total, Is.EqualTo(350m));
            Assert.That(r.Ticket.TotalFinal, Is.EqualTo(350m + recargoMp));
            Assert.That(r.Ticket.impuestos, Is.EqualTo("Efectivo + Mercado Pago"));
            Assert.That(r.Ticket.venta_Por_Productos.All(l => l.Recargo == 0m), Is.True);

            Assert.That(leidos.Count, Is.EqualTo(r.Ticket.Pagos.Count));
            for (int i = 0; i < leidos.Count; i++)
            {
                PagoVenta t = r.Ticket.Pagos[i], b = leidos[i];
                Assert.That(new object[] { t.Orden, t.IdMetodo, t.Metodo, t.MontoBase, t.Porcentaje, t.Recargo, t.Total },
                            Is.EqualTo(new object[] { b.Orden, b.IdMetodo, b.Metodo, b.MontoBase, b.Porcentaje, b.Recargo, b.Total }));
                Assert.That(b.EsHistorica, Is.False);
            }
        }

        [Test]
        public void RegistrarVentaMixta_ElRecargoSeRedondeaPorParte()
        {
            // 33,33 con Ualá: el recargo es ROUND(33,33 * pct / 100, 2) solo sobre esa parte.
            int uala = IdMetodo("Ualá");
            decimal pct = PorcentajeDe("Ualá");
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 33.34m, stock: 5);

            ResultadoVenta r = new VentaNegocio().RegistrarVentaMixta(Unidades(a, c, 1), new[] { Pago(uala, 33.33m), Pago(_efectivo, 0.01m) });

            decimal recargo = Math.Round(33.33m * pct / 100m, 2, MidpointRounding.AwayFromZero);
            Assert.That(Escalar<decimal>("SELECT Recargo FROM PagosVenta WHERE IdVenta = @v AND id_metodo = @m", P("@v", r.IdVenta), P("@m", uala)), Is.EqualTo(recargo));
            Assert.That(Escalar<decimal>("SELECT Total FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(33.34m + recargo));
            Assert.That(Escalar<int>("SELECT id_metodo FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(uala));
        }

        [Test]
        public void RegistrarVentaMixta_ElMismoMedioDosVecesQuedaEnUnaSolaFila()
        {
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 100m, stock: 5);

            ResultadoVenta r = new VentaNegocio().RegistrarVentaMixta(Unidades(a, c, 1),
                new[] { Pago(_efectivo, 30m), Pago(_debito, 50m), Pago(_efectivo, 20m) });

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PagosVenta WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(2));
            Assert.That(Escalar<decimal>("SELECT MontoBase FROM PagosVenta WHERE IdVenta = @v AND id_metodo = @m", P("@v", r.IdVenta), P("@m", _efectivo)), Is.EqualTo(50m));
        }

        [Test]
        public void RegistrarVentaMixta_SinStockSuficiente_GuardaIgualYAvisa()
        {
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 100m, stock: 1);

            ResultadoVenta r = new VentaNegocio().RegistrarVentaMixta(Unidades(a, c, 2), new[] { Pago(_efectivo, 120m), Pago(_debito, 80m) });

            Assert.That(r.IdVenta, Is.GreaterThan(0));
            Assert.That(r.Advertencias.Count, Is.EqualTo(1));
            Assert.That(StockDe(c), Is.EqualTo(1), "no se deja el stock en negativo");
            Assert.That(Escalar<bool>("SELECT StockDescontado FROM Venta_Por_Producto WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.False);
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PagosVenta WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(2));
        }

        // ---------- Todo o nada ----------

        [Test]
        public void RegistrarVentaMixta_SiUnArticuloNoExiste_NoQuedaNadaGuardado()
        {
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 100m, stock: 10);
            int ventasAntes = CantidadDeVentas(), pagosAntes = CantidadDePagos();

            var carrito = Unidades(a, c, 2).Concat(Unidades(2000000000, "NO-EXISTE", 1)).ToList();

            Assert.Throws<InvalidOperationException>(() =>
                new VentaNegocio().RegistrarVentaMixta(carrito, new[] { Pago(_efectivo, 100m), Pago(_debito, 100m) }));

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(CantidadDePagos(), Is.EqualTo(pagosAntes));
            Assert.That(StockDe(c), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaMixta_SiLosPagosNoCoincidenConLosPreciosDeLaBase_NoGuardaNada()
        {
            // La pantalla repartió 110 pero en la base el artículo vale 100 (cambió el precio mientras se cobraba).
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 100m, stock: 10);
            int ventasAntes = CantidadDeVentas(), pagosAntes = CantidadDePagos();

            var ex = Assert.Throws<InvalidOperationException>(() =>
                new VentaNegocio().RegistrarVentaMixta(Unidades(a, c, 1), new[] { Pago(_efectivo, 50m), Pago(_debito, 60m) }));

            Assert.That(ex.Message, Does.Contain("No se guardó nada"));
            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(CantidadDePagos(), Is.EqualTo(pagosAntes));
            Assert.That(StockDe(c), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaMixta_ConUnMedioInexistente_NoGuardaNada()
        {
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 100m, stock: 10);
            int ventasAntes = CantidadDeVentas();

            Assert.Throws<InvalidOperationException>(() =>
                new VentaNegocio().RegistrarVentaMixta(Unidades(a, c, 1), new[] { Pago(_efectivo, 50m), Pago(999999, 50m) }));

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaMixta_RechazaFiadoComoParteDelPago()
        {
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 100m, stock: 10);
            int fiado = IdMetodo("FIADO");
            int ventasAntes = CantidadDeVentas();

            var ex = Assert.Throws<ArgumentException>(() =>
                new VentaNegocio().RegistrarVentaMixta(Unidades(a, c, 1), new[] { Pago(_efectivo, 40m), Pago(fiado, 60m) }));

            Assert.That(ex.Message, Does.Contain("FIADO"));
            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c), Is.EqualTo(10));
        }

        [Test]
        public void RegistrarVentaMixta_ConEntradasInvalidas_LanzaExcepcionYNoGuardaNada()
        {
            string c = CodigoUnico();
            int a = NuevoArticulo(c, 100m, stock: 10);
            var negocio = new VentaNegocio();
            var pagos = new[] { Pago(_efectivo, 100m) };
            int ventasAntes = CantidadDeVentas();

            Assert.Throws<ArgumentNullException>(() => negocio.RegistrarVentaMixta(null, pagos));
            Assert.Throws<ArgumentNullException>(() => negocio.RegistrarVentaMixta(Unidades(a, c, 1), null));
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaMixta(new List<Articulos>(), pagos));
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaMixta(new List<Articulos> { new Articulos { Id = 0 } }, pagos));
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaMixta(Unidades(a, c, 1), new PagoSolicitado[0]));
            Assert.Throws<ArgumentException>(() => negocio.RegistrarVentaMixta(Unidades(a, c, 1), new PagoSolicitado[] { null }));

            Assert.That(CantidadDeVentas(), Is.EqualTo(ventasAntes));
            Assert.That(StockDe(c), Is.EqualTo(10));
        }

        // ---------- Lectura, arqueo y eliminación de la venta guardada ----------

        [Test]
        public void VentaMixtaGuardada_ApareceEnElHistorialConTodosSusMedios()
        {
            ResultadoVenta r = VentaDePrueba(out _, out _);

            Ventas v = new VentaNegocio().FiltrarFecha(DateTime.Today).Single(x => x.Id == r.IdVenta && !x.EsCobroDeuda);

            Assert.That(v.EsPagoMixto, Is.True);
            Assert.That(v.Pagos.Select(p => p.Metodo), Is.EqualTo(new[] { "Efectivo", "Mercado Pago" }));
            Assert.That(v.metododepago.MetodoPago, Is.EqualTo("Efectivo + Mercado Pago"));
            Assert.That(v.Id_metodo, Is.EqualTo(_mercadoPago));
            Assert.That(v.Total, Is.EqualTo(v.Pagos.Sum(p => p.Total)));
        }

        [Test]
        public void VentaMixtaGuardada_CuentaEnElArqueoYEnElTotalDelDia()
        {
            decimal recargoMp = CalculadoraPagos.Recargo(200m, PorcentajeDe("Mercado Pago"));
            ResultadoVenta r = VentaDePrueba(out _, out _);
            DateTime fecha = Escalar<DateTime>("SELECT Fecha FROM Ventas WHERE Id = @v", P("@v", r.IdVenta));

            InformeCaja informe = new Venta_Por_Producto_Negocio().ObtenerResumenInforme(fecha, fecha);

            Assert.That(informe.VentasConPagoMixto, Is.EqualTo(1));
            Assert.That(informe.EfectivoVentas, Is.EqualTo(150m));
            Assert.That(informe.DesgloseMetodos.Single(m => m.Nombre == "Mercado Pago").Total, Is.EqualTo(200m + recargoMp));
            Assert.That(informe.TotalGeneralRecaudado, Is.EqualTo(350m + recargoMp));
            Assert.That(new VentaNegocio().TotalPorRango(fecha, fecha), Is.EqualTo(350m + recargoMp));
        }

        [Test]
        public void EliminarVentaMixta_GuardaLaConstanciaDeCadaPagoDevuelveElStockYSaleDelArqueo()
        {
            decimal recargoMp = CalculadoraPagos.Recargo(200m, PorcentajeDe("Mercado Pago"));
            string c1, c2;
            ResultadoVenta r = VentaDePrueba(out c1, out c2);
            DateTime fecha = Escalar<DateTime>("SELECT Fecha FROM Ventas WHERE Id = @v", P("@v", r.IdVenta));

            ResultadoEliminacion e = new VentaNegocio().EliminarVentaConAuditoria(r.IdVenta, "prueba de pago mixto", "Pedro");

            // Constancia
            Assert.That(Escalar<string>("SELECT MetodoPago FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", e.IdAuditoria)), Is.EqualTo("Efectivo + Mercado Pago"));
            Assert.That(Escalar<decimal>("SELECT Total FROM VENTAS_ELIMINADAS WHERE IdAuditoria = @a", P("@a", e.IdAuditoria)), Is.EqualTo(350m + recargoMp));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a", P("@a", e.IdAuditoria)), Is.EqualTo(2));
            Assert.That(Escalar<decimal>("SELECT Recargo FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a AND Orden = 2", P("@a", e.IdAuditoria)), Is.EqualTo(recargoMp));
            Assert.That(Escalar<string>("SELECT MetodoPago FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a AND Orden = 1", P("@a", e.IdAuditoria)), Is.EqualTo("Efectivo"));
            Assert.That(Escalar<decimal>("SELECT SUM(Total) FROM VENTAS_ELIMINADAS_PAGOS WHERE IdAuditoria = @a", P("@a", e.IdAuditoria)), Is.EqualTo(350m + recargoMp));

            // La venta y sus pagos ya no están; el stock volvió
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas WHERE Id = @v", P("@v", r.IdVenta)), Is.EqualTo(0));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PagosVenta WHERE IdVenta = @v", P("@v", r.IdVenta)), Is.EqualTo(0));
            Assert.That(e.UnidadesRepuestas, Is.EqualTo(4));
            Assert.That(StockDe(c1), Is.EqualTo(10));
            Assert.That(StockDe(c2), Is.EqualTo(5));

            // Arqueo y total del día sin la venta eliminada
            InformeCaja informe = new Venta_Por_Producto_Negocio().ObtenerResumenInforme(fecha, fecha);
            Assert.That(informe.VentasConPagoMixto, Is.EqualTo(0));
            Assert.That(informe.EfectivoVentas, Is.EqualTo(0m));
            Assert.That(new VentaNegocio().TotalPorRango(fecha, fecha), Is.EqualTo(0m));
        }
    }
}
