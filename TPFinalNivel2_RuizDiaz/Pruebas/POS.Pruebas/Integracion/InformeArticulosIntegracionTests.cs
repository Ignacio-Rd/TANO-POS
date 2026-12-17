using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // "Informe de artículos" (F12): artículos vendidos en las últimas 24 horas, una fila por artículo con las unidades sumadas,
    // el stock actual y ordenados por nombre. Los que no se vendieron no aparecen. Con rollback.
    [TestFixture]
    [Category("Integracion")]
    public class InformeArticulosIntegracionTests : BaseIntegracion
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

        private static List<ArticuloVendido> Solo(IEnumerable<ArticuloVendido> filas, params string[] codigos)
        {
            return filas.Where(f => codigos.Contains(f.Codigo)).ToList();
        }

        [Test]
        public void SumaLasVentasDeCadaArticulo_UnaFilaPorArticulo_ConStockActual_OrdenadoPorNombre()
        {
            string cZ = CodigoUnico(), cA = CodigoUnico(), cSinVentas = CodigoUnico();
            int zanahoria = CrearArticulo(cZ, "Zanahoria", 10m, 5m, 40);
            int arroz = CrearArticulo(cA, "Arroz", 20m, 8m, 7);
            CrearArticulo(cSinVentas, "Banana", 30m, 9m, 12);
            int efectivo = IdMetodo("Efectivo"), fiado = IdMetodo("FIADO");

            int v1 = Venta(Dia.AddHours(9), 70m, efectivo);
            Linea(v1, Dia.AddHours(9), zanahoria, 3, 10m);
            Linea(v1, Dia.AddHours(9), arroz, 2, 20m);
            int v2 = Venta(Dia.AddHours(15), 40m, fiado, CrearCliente());   // fiada: también salió
            Linea(v2, Dia.AddHours(15), zanahoria, 4, 10m);
            int v3 = Venta(Dia.AddDays(2), 100m, efectivo);                  // fuera del período
            Linea(v3, Dia.AddDays(2), zanahoria, 10, 10m);

            List<ArticuloVendido> r = Solo(new InformeArticulosNegocio().ListarVendidos(Dia, Dia.AddHours(24)), cZ, cA, cSinVentas);

            Assert.That(r.Select(f => f.Nombre), Is.EqualTo(new[] { "Arroz", "Zanahoria" }),
                        "una fila por artículo, por nombre, y sin el que no se vendió");
            Assert.That(r[0].CantidadVendida, Is.EqualTo(2));
            Assert.That(r[0].StockActual, Is.EqualTo(7));
            Assert.That(r[1].CantidadVendida, Is.EqualTo(7), "3 + 4 fiadas; la venta de otro día no cuenta");
            Assert.That(r[1].StockActual, Is.EqualTo(40));
            Assert.That(r[1].Codigo, Is.EqualTo(cZ));
            Assert.That(r[1].Descripcion, Is.EqualTo("articulo de prueba"));
        }

        [Test]
        public void Ultimas24Horas_TomaLoVendidoDesdeHaceUnDiaHastaAhora()
        {
            string cReciente = CodigoUnico(), cViejo = CodigoUnico();
            int reciente = CrearArticulo(cReciente, "Reciente", 10m, 5m, 3);
            int viejo = CrearArticulo(cViejo, "Viejo", 10m, 5m, 3);
            int efectivo = IdMetodo("Efectivo");
            DateTime ahora = Escalar<DateTime>("SELECT GETDATE()");

            int v1 = Venta(ahora.AddHours(-2), 20m, efectivo);
            Linea(v1, ahora.AddHours(-2), reciente, 2, 10m);
            int v2 = Venta(ahora.AddHours(-23), 10m, efectivo);
            Linea(v2, ahora.AddHours(-23), reciente, 1, 10m);
            int v3 = Venta(ahora.AddHours(-25), 50m, efectivo);              // hace más de 24 horas
            Linea(v3, ahora.AddHours(-25), viejo, 5, 10m);

            List<ArticuloVendido> r = Solo(new InformeArticulosNegocio().ListarVendidosUltimas24Horas(), cReciente, cViejo);

            Assert.That(r, Has.Count.EqualTo(1), "lo vendido hace más de 24 horas no figura");
            Assert.That(r[0].Codigo, Is.EqualTo(cReciente));
            Assert.That(r[0].CantidadVendida, Is.EqualTo(3));
        }

        [Test]
        public void RangoHorario_IncluyeLosBordes_YNadaFuera()
        {
            string codigo = CodigoUnico();
            int articulo = CrearArticulo(codigo, "Rango", 10m, 5m, 9);
            int efectivo = IdMetodo("Efectivo");
            DateTime desde = Dia.AddHours(14), hasta = Dia.AddHours(16).AddSeconds(59);   // 14:00 a 16:00 (todo ese minuto)

            foreach (var venta in new[] { Tuple.Create(desde, 1), Tuple.Create(Dia.AddHours(16).AddSeconds(30), 2),
                                          Tuple.Create(desde.AddMinutes(-1), 10), Tuple.Create(Dia.AddHours(16).AddMinutes(1), 20) })
            {
                int v = Venta(venta.Item1, 10m * venta.Item2, efectivo);
                Linea(v, venta.Item1, articulo, venta.Item2, 10m);
            }

            List<ArticuloVendido> r = Solo(new InformeArticulosNegocio().ListarVendidos(desde, hasta), codigo);

            Assert.That(r, Has.Count.EqualTo(1));
            Assert.That(r[0].CantidadVendida, Is.EqualTo(3), "14:00 en punto y 16:00:30 entran; 13:59 y 16:01 no");
        }

        [Test]
        public void PeriodoAlReves_Rechaza()
        {
            Assert.Throws<ArgumentException>(() => new InformeArticulosNegocio().ListarVendidos(Dia.AddDays(1), Dia));
        }
    }
}
