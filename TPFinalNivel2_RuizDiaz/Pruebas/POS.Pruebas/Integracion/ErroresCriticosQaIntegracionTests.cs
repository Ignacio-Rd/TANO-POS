using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Cubre los tres errores críticos que dejó la auditoría QA:
    //  1) vender más de lo que hay en stock tiene que poder avisarse ANTES de cobrar,
    //  2) "Total por día" no puede contar el fiado como plata cobrada (sí los cobros de deudas),
    //  3) no puede haber dos métodos de pago con el mismo nombre.
    // Limpian a mano lo que crean (no usan el rollback automático).
    [TestFixture]
    [NUnit.Framework.Category("Integracion")]
    public class ErroresCriticosQaIntegracionTests : BaseConexion
    {
        private readonly List<int> _articulos = new List<int>();
        private readonly List<int> _clientes = new List<int>();
        private readonly List<string> _metodos = new List<string>();

        // Día lejano y sin datos reales, para que los totales sean exactos aunque la base tenga otras ventas.
        private static readonly DateTime Dia = new DateTime(2001, 3, 5);

        [SetUp]
        public void Preparar()
        {
            _articulos.Clear();
            _clientes.Clear();
            _metodos.Clear();
            LimpiarDia();
        }

        [TearDown]
        public void Limpiar()
        {
            LimpiarDia();

            foreach (int articulo in _articulos)
                Ejecutar("DELETE FROM ARTICULOS WHERE Id = @a", P("@a", articulo));

            foreach (int cliente in _clientes)
                Ejecutar("DELETE FROM PAGOS_DEUDORES WHERE IdCliente = @c; DELETE FROM Clientes WHERE Id = @c", P("@c", cliente));

            foreach (string metodo in _metodos)
                Ejecutar("DELETE FROM metodos_de_pago WHERE metodo_pago = @m", P("@m", metodo));
        }

        private static void LimpiarDia()
        {
            Ejecutar("DELETE FROM PAGOS_DEUDORES WHERE Fecha >= @d AND Fecha < @h", P("@d", Dia.AddDays(-1)), P("@h", Dia.AddDays(2)));
            Ejecutar("DELETE FROM Ventas WHERE Fecha >= @d AND Fecha < @h", P("@d", Dia.AddDays(-1)), P("@h", Dia.AddDays(2)));
        }

        private int NuevoArticulo(string codigo, int stock)
        {
            int id = CrearArticulo(codigo, "Articulo " + codigo, 100m, 60m, stock);
            _articulos.Add(id);
            return id;
        }

        private static List<Articulos> Unidades(int idArticulo, string codigo, int cantidad)
        {
            return Enumerable.Range(0, cantidad)
                             .Select(_ => new Articulos { Id = idArticulo, codigo = codigo, Nombre = "x" })
                             .ToList();
        }

        private static void VentaEn(DateTime fecha, decimal total, string metodo, int? idCliente = null)
        {
            Ejecutar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@f, @t, @m, @c)",
                     P("@f", fecha), P("@t", total), P("@m", IdMetodo(metodo)), P("@c", idCliente));
        }

        // ---------- 1) Aviso de stock ----------

        [Test]
        public void ControlarStock_SiNoAlcanza_InformaQueProductoYCuantoFalta()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, stock: 5);

            List<StockFaltante> faltantes = new VentaNegocio().ControlarStock(Unidades(id, codigo, 7));

            Assert.That(faltantes, Has.Count.EqualTo(1));
            Assert.That(faltantes[0].IdArticulo, Is.EqualTo(id));
            Assert.That(faltantes[0].Codigo, Is.EqualTo(codigo));
            Assert.That(faltantes[0].Pedido, Is.EqualTo(7));
            Assert.That(faltantes[0].Disponible, Is.EqualTo(5));
        }

        [Test]
        public void ControlarStock_SiAlcanzaJusto_NoAvisa()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, stock: 5);

            Assert.That(new VentaNegocio().ControlarStock(Unidades(id, codigo, 5)), Is.Empty);
        }

        [Test]
        public void ControlarStock_SoloListaLosProductosQueFaltan()
        {
            string c1 = CodigoUnico(), c2 = CodigoUnico();
            int a1 = NuevoArticulo(c1, stock: 10);
            int a2 = NuevoArticulo(c2, stock: 1);

            var carrito = Unidades(a1, c1, 3).Concat(Unidades(a2, c2, 4)).ToList();
            List<StockFaltante> faltantes = new VentaNegocio().ControlarStock(carrito);

            Assert.That(faltantes.Select(f => f.IdArticulo), Is.EqualTo(new[] { a2 }));
        }

        [Test]
        public void ControlarStock_NoModificaElStockNiGuardaNada()
        {
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, stock: 2);
            int ventasAntes = Escalar<int>("SELECT COUNT(*) FROM Ventas");

            new VentaNegocio().ControlarStock(Unidades(id, codigo, 9));

            Assert.That(StockDe(codigo), Is.EqualTo(2));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM Ventas"), Is.EqualTo(ventasAntes));
        }

        [Test]
        public void ControlarStock_ConCarritoVacioONulo_NoAvisa()
        {
            Assert.That(new VentaNegocio().ControlarStock(null), Is.Empty);
            Assert.That(new VentaNegocio().ControlarStock(new List<Articulos>()), Is.Empty);
        }

        [Test]
        public void VentaSinStockSuficiente_SigueRegistrandose_SinTopeDeStock()
        {
            // El aviso no bloquea: si el cajero elige cobrar igual, la venta se guarda como antes.
            string codigo = CodigoUnico();
            int id = NuevoArticulo(codigo, stock: 3);
            int efectivo = IdMetodo("Efectivo");

            ResultadoVenta r = null;
            Assert.DoesNotThrow(() => r = new VentaNegocio().RegistrarVentaCompleta(Unidades(id, codigo, 10), efectivo, "Efectivo", 1000m, 1000m));

            Assert.That(r.IdVenta, Is.GreaterThan(0));
            Assert.That(StockDe(codigo), Is.EqualTo(3), "El stock no se deja en negativo ni se toca cuando no alcanza.");

            Ejecutar("DELETE FROM Venta_Por_Producto WHERE IdVenta = @v; DELETE FROM Ventas WHERE Id = @v", P("@v", r.IdVenta));
        }

        // ---------- 2) Total por día ----------

        [Test]
        public void TotalDia_NoCuentaElFiado_YSumaLosCobrosDeDeudas()
        {
            int cliente = CrearCliente();
            _clientes.Add(cliente);

            VentaEn(Dia.AddHours(10), 1000m, "Efectivo");
            VentaEn(Dia.AddHours(11), 500m, "Débito");
            VentaEn(Dia.AddHours(12), 300m, "FIADO", cliente);
            Ejecutar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago) VALUES (@c, @f, 200, @m)",
                     P("@c", cliente), P("@f", Dia.AddHours(13)), P("@m", IdMetodo("Efectivo")));

            // 1000 + 500 (cobrado) + 200 (cobro de deuda); los 300 fiados todavía no entraron a la caja.
            Assert.That(new VentaNegocio().TotalDia(Dia), Is.EqualTo(1700m));
        }

        [Test]
        public void TotalDia_SoloCuentaLosMovimientosDeEseDia()
        {
            VentaEn(Dia.AddSeconds(-1), 888m, "Efectivo");                      // 23:59:59 del día anterior
            VentaEn(Dia, 100m, "Efectivo");                                      // 00:00:00 exacto
            VentaEn(Dia.AddHours(23).AddMinutes(59).AddSeconds(59), 10m, "Efectivo");
            VentaEn(Dia.AddDays(1), 999m, "Efectivo");                           // 00:00:00 del día siguiente

            Assert.That(new VentaNegocio().TotalDia(Dia), Is.EqualTo(110m));
        }

        [Test]
        public void TotalDia_SinMovimientos_EsCero()
        {
            Assert.That(new VentaNegocio().TotalDia(Dia), Is.EqualTo(0m));
        }

        [Test]
        public void TotalPorRango_UsaElMismoCriterioQueTotalDia()
        {
            int cliente = CrearCliente();
            _clientes.Add(cliente);

            VentaEn(Dia.AddHours(9).AddMinutes(59), 7m, "Efectivo");             // antes del rango
            VentaEn(Dia.AddHours(10).AddMinutes(30), 400m, "Efectivo");
            VentaEn(Dia.AddHours(11).AddMinutes(10), 300m, "FIADO", cliente);    // fiado: no cuenta
            Ejecutar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago) VALUES (@c, @f, 50, @m)",
                     P("@c", cliente), P("@f", Dia.AddHours(11).AddMinutes(20)), P("@m", IdMetodo("Efectivo")));
            VentaEn(Dia.AddHours(12), 5m, "Efectivo");                           // después del rango

            decimal total = new VentaNegocio().TotalPorRango(Dia.AddHours(10), Dia.AddHours(11).AddMinutes(59).AddSeconds(59));

            Assert.That(total, Is.EqualTo(450m));
        }

        // ---------- 3) Métodos de pago duplicados ----------

        private static Metodo_de_pago Metodo(string nombre, decimal porcentaje = 5m)
        {
            return new Metodo_de_pago { MetodoPago = nombre, porcentaje = porcentaje, FondoInicial = 0m };
        }

        [TestCase("Efectivo")]
        [TestCase("efectivo")]
        [TestCase("  EFECTIVO  ")]
        public void AgregarMetodo_ConNombreRepetido_SeRechaza(string nombre)
        {
            int antes = Escalar<int>("SELECT COUNT(*) FROM metodos_de_pago");

            var ex = Assert.Throws<InvalidOperationException>(() => new MetodoDePagoNegocio().agregarMetodopago(Metodo(nombre)));

            Assert.That(ex.Message, Does.Contain("Ya existe"));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM metodos_de_pago"), Is.EqualTo(antes));
        }

        [Test]
        public void AgregarMetodo_ConNombreVacio_SeRechaza()
        {
            Assert.Throws<InvalidOperationException>(() => new MetodoDePagoNegocio().agregarMetodopago(Metodo("   ")));
        }

        [Test]
        public void AgregarMetodo_ConNombreNuevo_SeGuardaSinEspaciosDeLosCostados()
        {
            string nombre = "QA" + Guid.NewGuid().ToString("N").Substring(0, 8);
            _metodos.Add(nombre);

            new MetodoDePagoNegocio().agregarMetodopago(Metodo("  " + nombre + "  "));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM metodos_de_pago WHERE metodo_pago = @m", P("@m", nombre)), Is.EqualTo(1));
        }

        [Test]
        public void ModificarMetodo_ConElNombreDeOtro_SeRechaza()
        {
            string nombre = "QA" + Guid.NewGuid().ToString("N").Substring(0, 8);
            _metodos.Add(nombre);
            new MetodoDePagoNegocio().agregarMetodopago(Metodo(nombre));
            int id = IdMetodo(nombre);

            Assert.Throws<InvalidOperationException>(() => new MetodoDePagoNegocio().modificarMetodoPago(id, "Efectivo", 5m, 0m));
            Assert.That(Escalar<string>("SELECT metodo_pago FROM metodos_de_pago WHERE id_metodo = @i", P("@i", id)), Is.EqualTo(nombre));
        }

        [Test]
        public void ModificarMetodo_ConSuPropioNombre_SePuedeGuardar()
        {
            // Cambiar solo el porcentaje o el fondo inicial no es un duplicado de sí mismo.
            string nombre = "QA" + Guid.NewGuid().ToString("N").Substring(0, 8);
            _metodos.Add(nombre);
            new MetodoDePagoNegocio().agregarMetodopago(Metodo(nombre, 5m));
            int id = IdMetodo(nombre);

            new MetodoDePagoNegocio().modificarMetodoPago(id, nombre, 8m, 100m);

            Assert.That(PorcentajeDe(nombre), Is.EqualTo(8m));
        }
    }
}
