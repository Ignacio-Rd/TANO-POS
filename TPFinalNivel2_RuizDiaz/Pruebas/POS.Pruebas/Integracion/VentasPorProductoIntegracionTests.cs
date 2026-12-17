using System;
using System.Data;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // "Ventas por producto" (F10): cuántas unidades de un artículo salieron en el período, con cualquier medio (fiadas incluidas).
    // Solo unidades: la plata de cada medio está en el historial y en el cierre de caja. Datos de 2001, con rollback.
    [TestFixture]
    [Category("Integracion")]
    public class VentasPorProductoIntegracionTests : BaseIntegracion
    {
        private static readonly DateTime Dia = new DateTime(2001, 3, 7);

        private int Venta(DateTime fecha, decimal total, int metodo, int? cliente = null)
        {
            return Insertar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@f, @t, @m, @c)",
                            P("@f", fecha), P("@t", total), P("@m", metodo), P("@c", cliente));
        }

        private void Linea(int idVenta, DateTime fecha, int idArticulo, int cantidad, decimal precio)
        {
            Ejecutar("INSERT INTO Venta_Por_Producto (IdVenta, Fecha, IdArticulo, Producto, Cantidad, PrecioUnitario, ImporteLinea) " +
                     "VALUES (@v, @f, @a, 'prueba', @c, @pu, @i)",
                     P("@v", idVenta), P("@f", fecha), P("@a", idArticulo), P("@c", cantidad), P("@pu", precio), P("@i", precio * cantidad));
        }

        [Test]
        public void CuentaTodasLasUnidadesQueSalieronEnElPeriodo_FiadasIncluidas_YNoMuestraPlata()
        {
            string codigo = CodigoUnico();
            int articulo = CrearArticulo(codigo, "Gaseosa", 100m, 60m, 50);
            int otro = CrearArticulo(CodigoUnico(), "Papas", 50m, 20m, 50);
            int efectivo = IdMetodo("Efectivo"), mercadoPago = IdMetodo("Mercado Pago"), fiado = IdMetodo("FIADO");
            int cliente = CrearCliente();

            int v1 = Venta(Dia.AddHours(9), 300m, efectivo);
            Linea(v1, Dia.AddHours(9), articulo, 3, 100m);
            Linea(v1, Dia.AddHours(9), otro, 7, 50m);                         // otro artículo: no cuenta
            int v2 = Venta(Dia.AddHours(10), 200m, mercadoPago);
            Linea(v2, Dia.AddHours(10), articulo, 2, 100m);
            int v3 = Venta(Dia.AddHours(11), 400m, fiado, cliente);           // fiada: también salió, cuenta
            Linea(v3, Dia.AddHours(11), articulo, 4, 100m);
            int v4 = Venta(Dia.AddDays(1).AddHours(9), 500m, efectivo);       // otro día: no cuenta
            Linea(v4, Dia.AddDays(1).AddHours(9), articulo, 5, 100m);

            DataTable r = new Venta_Por_Producto_Negocio().CargarVentasEnDataGridView(codigo, Dia, Dia.AddDays(1).AddSeconds(-1));

            Assert.That(r.Columns.Count, Is.EqualTo(1), "solo las unidades, sin total recaudado");
            Assert.That(r.Columns[0].ColumnName, Is.EqualTo("UnidadesVendidas"));
            Assert.That(r.Rows.Count, Is.EqualTo(1));
            Assert.That(Convert.ToInt32(r.Rows[0]["UnidadesVendidas"]), Is.EqualTo(9), "3 en efectivo + 2 con Mercado Pago + 4 fiadas");
        }

        [Test]
        public void SinVentasEnElPeriodo_DaCero()
        {
            string codigo = CodigoUnico();
            CrearArticulo(codigo, "Sin ventas", 100m, 60m, 5);

            DataTable r = new Venta_Por_Producto_Negocio().CargarVentasEnDataGridView(codigo, Dia, Dia.AddDays(1).AddSeconds(-1));

            Assert.That(Convert.ToInt32(r.Rows[0]["UnidadesVendidas"]), Is.EqualTo(0));
        }
    }
}
