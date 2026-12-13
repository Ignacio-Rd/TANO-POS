using System.Collections.Generic;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Regresión: el ingreso de mercadería sumaba dos veces el stock de los ítems cargados con
    // "ACTUALIZAR PRECIO E INGRESAR STOCK" (una al añadirlos a la lista y otra al finalizar).
    // Ahora todo se aplica una sola vez, en GuardarCompraFinal.
    [TestFixture]
    [Category("Integracion")]
    public class IngresoMercaderiaIntegracionTests : BaseIntegracion
    {
        [Test]
        public void GuardarCompraFinal_ConPreciosNuevos_SumaElStockUnaSolaVezYActualizaLosPrecios()
        {
            string codigo = CodigoUnico();
            CrearArticulo(codigo, "Ingreso con precios", precio: 100m, costo: 60m, stock: 10);
            int proveedor = CrearProveedor();

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra
                {
                    IdProducto = codigo, Cantidad = 5, PrecioCosto = 70m, PrecioVenta = 120m,
                    Monto = 350m, ActualizaPrecios = true
                }
            };

            new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 0m, 350m);

            Assert.That(StockDe(codigo), Is.EqualTo(15), "El stock debe sumarse una sola vez (10 + 5).");
            Assert.That(CostoDe(codigo), Is.EqualTo(70m));
            Assert.That(PrecioDe(codigo), Is.EqualTo(120m));
        }

        [Test]
        public void GuardarCompraFinal_SinPreciosNuevos_SumaElStockYNoTocaLosPrecios()
        {
            string codigo = CodigoUnico();
            CrearArticulo(codigo, "Ingreso solo cantidad", precio: 100m, costo: 60m, stock: 10);
            int proveedor = CrearProveedor();

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra { IdProducto = codigo, Cantidad = 3, PrecioCosto = 999m, PrecioVenta = 999m, Monto = 180m }
            };

            new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 0m, 180m);

            Assert.That(StockDe(codigo), Is.EqualTo(13));
            Assert.That(CostoDe(codigo), Is.EqualTo(60m));
            Assert.That(PrecioDe(codigo), Is.EqualTo(100m));
        }

        // ---------- Pago con método (el cierre de caja lo descuenta del método elegido) ----------

        [Test]
        public void GuardarCompraFinal_GuardaElPagoConSuMetodoYSuCompra()
        {
            string codigo = CodigoUnico();
            CrearArticulo(codigo, "Ingreso con pago", precio: 100m, costo: 60m, stock: 0);
            int proveedor = CrearProveedor();
            int efectivo = IdMetodo("Efectivo");

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra { IdProducto = codigo, Cantidad = 4, PrecioCosto = 60m, Monto = 240m }
            };

            int idCompra = new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 100m, 240m, efectivo);

            Assert.That(Escalar<decimal>("SELECT Monto FROM PAGOS_PROVEEDORES WHERE IdCompra = @c", P("@c", idCompra)), Is.EqualTo(100m));
            Assert.That(Escalar<int>("SELECT IdMetodoPago FROM PAGOS_PROVEEDORES WHERE IdCompra = @c", P("@c", idCompra)), Is.EqualTo(efectivo));
            Assert.That(Escalar<decimal>("SELECT TotalCompra FROM COMPRAS WHERE Id = @c", P("@c", idCompra)), Is.EqualTo(240m));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM DETALLE_COMPRAS WHERE IdCompra = @c", P("@c", idCompra)), Is.EqualTo(1));
        }

        [Test]
        public void GuardarCompraFinal_SiSePagaAlgoSinMetodo_LanzaErrorYNoGuardaNada()
        {
            string codigo = CodigoUnico();
            CrearArticulo(codigo, "Pago sin metodo", precio: 100m, costo: 60m, stock: 10);
            int proveedor = CrearProveedor();

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra { IdProducto = codigo, Cantidad = 2, PrecioCosto = 60m, Monto = 120m }
            };

            Assert.Throws<System.ArgumentException>(() =>
                new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 50m, 120m, null));

            Assert.That(StockDe(codigo), Is.EqualTo(10));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM COMPRAS WHERE IdProveedor = @p", P("@p", proveedor)), Is.EqualTo(0));
        }

        [Test]
        public void GuardarCompraFinal_ConListaVacia_LanzaArgumentException()
        {
            int proveedor = CrearProveedor();

            Assert.Throws<System.ArgumentException>(() =>
                new ClienteNegocio().GuardarCompraFinal(proveedor, new List<DetalleCompra>(), 0m, 0m));
        }
    }

    // Probar el "todo o nada" exige que la transacción de la compra se deshaga de verdad; dentro del TransactionScope de
    // las otras pruebas ese rollback también borraría los datos de la prueba. Por eso va aparte (igual que las pruebas
    // de venta atómica): usa la base de verdad y limpia a mano en TearDown lo que crea.
    [TestFixture]
    [Category("Integracion")]
    public class IngresoMercaderiaAtomicoIntegracionTests : BaseConexion
    {
        private readonly List<string> _codigos = new List<string>();
        private readonly List<int> _proveedores = new List<int>();

        [SetUp]
        public void Preparar()
        {
            _codigos.Clear();
            _proveedores.Clear();
        }

        [TearDown]
        public void Limpiar()
        {
            foreach (int proveedor in _proveedores)
            {
                var p = P("@p", proveedor);
                Ejecutar(
                    "DELETE FROM PAGOS_PROVEEDORES WHERE IdProveedor = @p; " +
                    "DELETE FROM DETALLE_COMPRAS WHERE IdCompra IN (SELECT Id FROM COMPRAS WHERE IdProveedor = @p); " +
                    "DELETE FROM COMPRAS WHERE IdProveedor = @p; " +
                    "DELETE FROM PROVEEDORES WHERE Id = @p", p);
            }

            foreach (string codigo in _codigos)
                Ejecutar("DELETE FROM ARTICULOS WHERE Codigo = @c", P("@c", codigo));
        }

        [Test]
        public void GuardarCompraFinal_SiUnProductoNoExiste_SeDeshaceTodo()
        {
            string existente = CodigoUnico();
            string inexistente = CodigoUnico();   // no se crea en la base
            CrearArticulo(existente, "Existente", precio: 100m, costo: 60m, stock: 10);
            _codigos.Add(existente);
            int proveedor = CrearProveedor();
            _proveedores.Add(proveedor);
            int efectivo = IdMetodo("Efectivo");

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra { IdProducto = existente, Cantidad = 5, PrecioCosto = 70m, PrecioVenta = 120m, Monto = 350m, ActualizaPrecios = true },
                new DetalleCompra { IdProducto = inexistente, Cantidad = 1, PrecioCosto = 10m, Monto = 10m }
            };

            var error = Assert.Throws<System.InvalidOperationException>(() =>
                new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 360m, 360m, efectivo));

            Assert.That(error.Message, Does.Contain(inexistente));
            // El primer producto NO quedó con stock ni precios nuevos, y no hay compra, detalle ni pago huérfanos.
            Assert.That(StockDe(existente), Is.EqualTo(10), "el stock no debe haberse sumado");
            Assert.That(CostoDe(existente), Is.EqualTo(60m));
            Assert.That(PrecioDe(existente), Is.EqualTo(100m));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM COMPRAS WHERE IdProveedor = @p", P("@p", proveedor)), Is.EqualTo(0));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_PROVEEDORES WHERE IdProveedor = @p", P("@p", proveedor)), Is.EqualTo(0));
        }

        [Test]
        public void GuardarCompraFinal_SiTodoSaleBien_QuedaGuardadoYConfirmado()
        {
            string codigo = CodigoUnico();
            CrearArticulo(codigo, "Compra confirmada", precio: 100m, costo: 60m, stock: 1);
            _codigos.Add(codigo);
            int proveedor = CrearProveedor();
            _proveedores.Add(proveedor);

            var lista = new List<DetalleCompra>
            {
                new DetalleCompra { IdProducto = codigo, Cantidad = 2, PrecioCosto = 60m, Monto = 120m }
            };

            int idCompra = new ClienteNegocio().GuardarCompraFinal(proveedor, lista, 120m, 120m, IdMetodo("Efectivo"));

            Assert.That(idCompra, Is.GreaterThan(0));
            Assert.That(StockDe(codigo), Is.EqualTo(3));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PAGOS_PROVEEDORES WHERE IdCompra = @c", P("@c", idCompra)), Is.EqualTo(1));
        }
    }
}
