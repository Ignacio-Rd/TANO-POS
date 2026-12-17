using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_;
using NUnit.Framework;

namespace POS.Pruebas.Integracion
{
    // Ventas históricas (anteriores a PagosVenta) y ventas mixtas leídas por la vista vw_PagosVenta: historial, detalle,
    // arqueo y total por día. Los datos se siembran con SQL en una fecha de 2001 (rollback automático de BaseIntegracion).
    [TestFixture]
    [Category("Integracion")]
    public class PagoMixtoHistoricoYArqueoIntegracionTests : BaseIntegracion
    {
        private static readonly DateTime Dia = new DateTime(2001, 3, 6);
        private static readonly DateTime Inicio = Dia;
        private static readonly DateTime Fin = Dia.AddDays(1).AddSeconds(-1);

        private int _efectivo, _mercadoPago, _debito, _fiado;

        [SetUp]
        public void PrepararMetodos()
        {
            _efectivo = IdMetodo("Efectivo");
            _mercadoPago = IdMetodo("Mercado Pago");
            _debito = IdMetodo("Débito");
            _fiado = IdMetodo("FIADO");
        }

        // ---------- Siembra ----------

        // Una venta como las de antes: solo Ventas, sin filas en PagosVenta.
        private int VentaHistorica(DateTime fecha, decimal total, int metodo, int? cliente = null)
        {
            return Insertar("INSERT INTO Ventas (Fecha, Total, id_metodo, IdCliente) VALUES (@f, @t, @m, @c)",
                            P("@f", fecha), P("@t", total), P("@m", metodo), P("@c", cliente));
        }

        // Una venta mixta tal como la guarda RegistrarVentaMixta: Total = suma de las partes, id_metodo = la de mayor importe.
        private int VentaMixta(DateTime fecha, params (int metodo, decimal montoBase, decimal porcentaje)[] partes)
        {
            var calculadas = partes.Select((p, i) =>
            {
                decimal recargo = Math.Round(p.montoBase * p.porcentaje / 100m, 2, MidpointRounding.AwayFromZero);
                return new { Orden = i + 1, p.metodo, p.montoBase, p.porcentaje, recargo, total = p.montoBase + recargo };
            }).ToList();

            int principal = calculadas.OrderByDescending(c => c.total).ThenBy(c => c.Orden).First().metodo;
            int id = Insertar("INSERT INTO Ventas (Fecha, Total, id_metodo) VALUES (@f, @t, @m)",
                              P("@f", fecha), P("@t", calculadas.Sum(c => c.total)), P("@m", principal));

            foreach (var c in calculadas)
            {
                Ejecutar("INSERT INTO PagosVenta (IdVenta, Orden, id_metodo, MontoBase, Porcentaje, Recargo, Total) VALUES (@v, @o, @m, @b, @p, @r, @t)",
                         P("@v", id), P("@o", c.Orden), P("@m", c.metodo), P("@b", c.montoBase), P("@p", c.porcentaje), P("@r", c.recargo), P("@t", c.total));
            }
            return id;
        }

        private void Linea(int idVenta, DateTime fecha, string producto, int cantidad, decimal precio)
        {
            Ejecutar("INSERT INTO Venta_Por_Producto (IdVenta, Fecha, Producto, Cantidad, PrecioUnitario, ImporteLinea) VALUES (@v, @f, @p, @c, @pu, @i)",
                     P("@v", idVenta), P("@f", fecha), P("@p", producto), P("@c", cantidad), P("@pu", precio), P("@i", precio * cantidad));
        }

        private void CobroDeudor(int cliente, decimal monto, int metodo)
        {
            Ejecutar("INSERT INTO PAGOS_DEUDORES (IdCliente, Fecha, Monto, IdMetodoPago) VALUES (@c, @f, @m, @mp)",
                     P("@c", cliente), P("@f", Dia.AddHours(15)), P("@m", monto), P("@mp", metodo));
        }

        // ---------- Compatibilidad con ventas históricas ----------

        [Test]
        public void VentaHistorica_LaVistaLeDerivaUnaSolaParteConSuTotalYMetodo()
        {
            int id = VentaHistorica(Dia.AddHours(10), 1050m, _debito);

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM vw_PagosVenta WHERE IdVenta = @v", P("@v", id)), Is.EqualTo(1));
            Assert.That(Escalar<int>("SELECT Orden FROM vw_PagosVenta WHERE IdVenta = @v", P("@v", id)), Is.EqualTo(1));
            Assert.That(Escalar<int>("SELECT id_metodo FROM vw_PagosVenta WHERE IdVenta = @v", P("@v", id)), Is.EqualTo(_debito));
            Assert.That(Escalar<decimal>("SELECT Total FROM vw_PagosVenta WHERE IdVenta = @v", P("@v", id)), Is.EqualTo(1050m));
            Assert.That(Escalar<bool>("SELECT EsHistorica FROM vw_PagosVenta WHERE IdVenta = @v", P("@v", id)), Is.True);
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM vw_PagosVenta WHERE IdVenta = @v AND MontoBase IS NULL AND Recargo IS NULL", P("@v", id)), Is.EqualTo(1),
                        "el subtotal original de una venta histórica no se conoce");
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM PagosVenta WHERE IdVenta = @v", P("@v", id)), Is.EqualTo(0), "no se copian datos a PagosVenta");
        }

        [Test]
        public void VentaConFilasEnPagosVenta_NoSeDuplicaComoHistorica()
        {
            int id = VentaMixta(Dia.AddHours(10), (_efectivo, 600m, 0m), (_mercadoPago, 400m, 10m));

            Assert.That(Escalar<int>("SELECT COUNT(*) FROM vw_PagosVenta WHERE IdVenta = @v", P("@v", id)), Is.EqualTo(2));
            Assert.That(Escalar<int>("SELECT COUNT(*) FROM vw_PagosVenta WHERE IdVenta = @v AND EsHistorica = 1", P("@v", id)), Is.EqualTo(0));
        }

        [Test]
        public void ObtenerPagosDeVenta_Historica_DevuelveUnaParteConElTotalComoBase()
        {
            int id = VentaHistorica(Dia.AddHours(10), 1050m, _debito);

            PagoVenta p = new Venta_Por_Producto_Negocio().ObtenerPagosDeVenta(id).Single();

            Assert.That(p.EsHistorica, Is.True);
            Assert.That(p.IdMetodo, Is.EqualTo(_debito));
            Assert.That(p.Metodo, Is.EqualTo("Débito"));
            Assert.That(p.Total, Is.EqualTo(1050m));
            Assert.That(p.MontoBase, Is.EqualTo(1050m));
            Assert.That(p.Recargo, Is.EqualTo(0m));
        }

        [Test]
        public void FiltrarFecha_MezclaVentasHistoricasMixtasYCobrosSinPerderNinguna()
        {
            int cliente = CrearCliente();
            int historica = VentaHistorica(Dia.AddHours(9), 1050m, _debito);
            int mixta = VentaMixta(Dia.AddHours(11), (_efectivo, 6000m, 0m), (_mercadoPago, 900m, 10m));
            CobroDeudor(cliente, 200m, _efectivo);

            List<Ventas> lista = new VentaNegocio().FiltrarFecha(Dia);

            Ventas h = lista.Single(v => v.Id == historica && !v.EsCobroDeuda);
            Assert.That(h.Pagos.Count, Is.EqualTo(1));
            Assert.That(h.EsPagoMixto, Is.False);
            Assert.That(h.Pagos[0].EsHistorica, Is.True);
            Assert.That(h.metododepago.MetodoPago, Is.EqualTo("Débito"));
            Assert.That(h.Total, Is.EqualTo(1050m));

            Ventas m = lista.Single(v => v.Id == mixta && !v.EsCobroDeuda);
            Assert.That(m.EsPagoMixto, Is.True);
            Assert.That(m.metododepago.MetodoPago, Is.EqualTo("Efectivo + Mercado Pago"));
            Assert.That(m.Id_metodo, Is.EqualTo(_efectivo), "6.000 en efectivo es la parte mayor");
            Assert.That(m.Total, Is.EqualTo(6990m));
            Assert.That(m.Pagos.Select(p => p.Total), Is.EqualTo(new[] { 6000m, 990m }));
            Assert.That(m.Pagos[1].MontoBase, Is.EqualTo(900m));
            Assert.That(m.Pagos[1].Recargo, Is.EqualTo(90m));

            Ventas cobro = lista.Single(v => v.EsCobroDeuda && v.IdCliente == cliente);
            Assert.That(cobro.Total, Is.EqualTo(200m));
            Assert.That(cobro.Pagos.Count, Is.EqualTo(1));
        }

        [Test]
        public void ConsultaRango_DevuelveCadaVentaUnaSolaVezAunqueTengaVariosPagos()
        {
            int mixta = VentaMixta(Dia.AddHours(11), (_efectivo, 500m, 0m), (_debito, 300m, 5m), (_mercadoPago, 200m, 10m));
            decimal deuda;

            List<Ventas> lista = new VentaNegocio().ConsultaRango(Inicio, Fin, out deuda);

            Assert.That(lista.Count(v => v.Id == mixta && !v.EsCobroDeuda), Is.EqualTo(1));
            Assert.That(lista.Single(v => v.Id == mixta && !v.EsCobroDeuda).Pagos.Select(p => p.Orden), Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void ObtenerDetallePorId_Historica_RecargaLasLineasConElPorcentajeDelMetodo()
        {
            decimal pct = PorcentajeDe("Débito");
            int id = VentaHistorica(Dia.AddHours(10), 1000m + 1000m * pct / 100m, _debito);
            Linea(id, Dia.AddHours(10), "Gaseosa", 2, 500m);

            Venta_Por_Producto linea = new Venta_Por_Producto_Negocio().ObtenerDetallePorId(id).Single();

            Assert.That(linea.Recargo, Is.EqualTo(Math.Round(1000m * pct / 100m, 2, MidpointRounding.AwayFromZero)));
            Assert.That(linea.ImporteLinea, Is.EqualTo(1000m + linea.Recargo));
        }

        [Test]
        public void ObtenerDetallePorId_Mixta_MuestraLasLineasSinRecargo()
        {
            int id = VentaMixta(Dia.AddHours(10), (_efectivo, 600m, 0m), (_mercadoPago, 400m, 10m));
            Linea(id, Dia.AddHours(10), "Gaseosa", 2, 500m);

            Venta_Por_Producto linea = new Venta_Por_Producto_Negocio().ObtenerDetallePorId(id).Single();

            Assert.That(linea.Recargo, Is.EqualTo(0m));
            Assert.That(linea.ImporteLinea, Is.EqualTo(1000m));
        }

        // ---------- Arqueo ----------

        [Test]
        public void Arqueo_CadaParteDeUnaVentaMixtaSumaASuMedio()
        {
            int cliente = CrearCliente();
            VentaMixta(Dia.AddHours(11), (_efectivo, 6000m, 0m), (_mercadoPago, 900m, 10m));   // 6.000 + 990
            VentaHistorica(Dia.AddHours(12), 1000m, _efectivo);
            VentaHistorica(Dia.AddHours(13), 525m, _debito);
            VentaHistorica(Dia.AddHours(14), 300m, _fiado, cliente);

            InformeCaja informe = new Venta_Por_Producto_Negocio().ObtenerResumenInforme(Inicio, Fin);

            Assert.That(informe.EfectivoVentas, Is.EqualTo(7000m), "solo la parte en efectivo de la venta mixta + la venta en efectivo");
            Assert.That(informe.DesgloseMetodos.Single(m => m.Nombre == "Mercado Pago").Total, Is.EqualTo(990m));
            Assert.That(informe.DesgloseMetodos.Single(m => m.Nombre == "Débito").Total, Is.EqualTo(525m));
            Assert.That(informe.DesgloseMetodos.Any(m => m.Nombre == "Efectivo" || m.Nombre == "FIADO"), Is.False);
            Assert.That(informe.VentasFiadasNuevas, Is.EqualTo(300m));
            Assert.That(informe.VentasConPagoMixto, Is.EqualTo(1));
            Assert.That(informe.TotalGeneralRecaudado, Is.EqualTo(7000m + 990m + 525m));
        }

        [Test]
        public void Arqueo_ElEfectivoNetoDescuentaLasSalidasDeLaParteEnEfectivo()
        {
            int proveedor = CrearProveedor();
            VentaMixta(Dia.AddHours(11), (_efectivo, 400m, 0m), (_debito, 600m, 5m));
            Ejecutar("INSERT INTO PAGOS_PROVEEDORES (IdProveedor, Monto, Fecha, IdMetodoPago) VALUES (@p, 150, @f, @m)",
                     P("@p", proveedor), P("@f", Dia.AddHours(12)), P("@m", _efectivo));
            Ejecutar("INSERT INTO PAGOS_VARIOS (IdCategoria, IdMetodoPago, Monto, Fecha) VALUES (@c, @m, 50, @f)",
                     P("@c", IdCategoriaPagoVario()), P("@m", _efectivo), P("@f", Dia.AddHours(12)));

            InformeCaja informe = new Venta_Por_Producto_Negocio().ObtenerResumenInforme(Inicio, Fin);

            Assert.That(informe.EfectivoVentas, Is.EqualTo(200m));     // 400 - 150 - 50
            Assert.That(informe.DesgloseMetodos.Single(m => m.Nombre == "Débito").Total, Is.EqualTo(630m));
        }

        [Test]
        public void Arqueo_VentasConPagoMixtoCuentaSoloLasDeMasDeUnMedio()
        {
            VentaHistorica(Dia.AddHours(9), 100m, _efectivo);
            VentaMixta(Dia.AddHours(10), (_debito, 100m, 5m));                                   // nueva, pero con un solo medio
            VentaMixta(Dia.AddHours(11), (_efectivo, 50m, 0m), (_debito, 50m, 5m));
            VentaMixta(Dia.AddHours(12), (_efectivo, 10m, 0m), (_debito, 10m, 5m), (_mercadoPago, 10m, 10m));
            VentaMixta(Dia.AddDays(1).AddHours(1), (_efectivo, 10m, 0m), (_debito, 10m, 5m));     // otro día: no entra

            InformeCaja informe = new Venta_Por_Producto_Negocio().ObtenerResumenInforme(Inicio, Fin);

            Assert.That(informe.VentasConPagoMixto, Is.EqualTo(2));
        }

        [Test]
        public void Arqueo_UnMedioQueSoloAparecioEnUnaVentaMixtaIgualFiguraEnElDesglose()
        {
            VentaMixta(Dia.AddHours(10), (_efectivo, 900m, 0m), (_mercadoPago, 100m, 10m));

            InformeCaja informe = new Venta_Por_Producto_Negocio().ObtenerResumenInforme(Inicio, Fin);

            Assert.That(informe.DesgloseMetodos.Single(m => m.Nombre == "Mercado Pago").Total, Is.EqualTo(110m));
        }

        // ---------- Total por día ----------

        [Test]
        public void TotalDia_SumaTodasLasPartesDeLasVentasMixtasYDejaAfueraElFiado()
        {
            int cliente = CrearCliente();
            VentaMixta(Dia.AddHours(11), (_efectivo, 6000m, 0m), (_mercadoPago, 900m, 10m));   // 6.990
            VentaHistorica(Dia.AddHours(12), 1000m, _efectivo);
            VentaHistorica(Dia.AddHours(13), 300m, _fiado, cliente);
            CobroDeudor(cliente, 100m, _debito);
            VentaHistorica(Dia.AddDays(1).AddHours(1), 5000m, _efectivo);                         // otro día

            var negocio = new VentaNegocio();

            Assert.That(negocio.TotalDia(Dia), Is.EqualTo(6990m + 1000m + 100m));
            Assert.That(negocio.TotalPorRango(Dia.AddHours(11), Dia.AddHours(11)), Is.EqualTo(6990m));
            Assert.That(negocio.TotalPorRango(Dia.AddHours(12), Dia.AddHours(15)), Is.EqualTo(1000m + 100m), "el cobro es a las 15: entra; el fiado no");
        }
    }
}
