using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // Cuentas del pago mixto (sin base de datos): el recargo de cada medio se aplica solo sobre su parte,
    // cada parte se redondea a 2 decimales y el total cobrado es la suma exacta de las partes.
    [TestFixture]
    [Category("Unitaria")]
    public class CalculadoraPagosTests
    {
        private const int Efectivo = 2, MercadoPago = 4, Debito = 6, Uala = 10;

        private static PagoSolicitado Pago(int idMetodo, decimal montoBase, decimal porcentaje, string metodo = null)
        {
            return new PagoSolicitado { IdMetodo = idMetodo, Metodo = metodo ?? ("Medio " + idMetodo), Porcentaje = porcentaje, MontoBase = montoBase };
        }

        // ---------- Proporcionalidad ----------

        [Test]
        public void Calcular_ElRecargoDeUnMedioSeAplicaSoloSobreSuParte()
        {
            // Compra de 6.900: 6.000 en efectivo (sin recargo) y 900 con Mercado Pago (+10% => 90 solo sobre esos 900).
            ResultadoPagos r = CalculadoraPagos.Calcular(6900m, new[]
            {
                Pago(Efectivo, 6000m, 0m, "Efectivo"),
                Pago(MercadoPago, 900m, 10m, "Mercado Pago")
            });

            Assert.That(r.Pagos.Count, Is.EqualTo(2));
            Assert.That(r.Pagos[0].Recargo, Is.EqualTo(0m));
            Assert.That(r.Pagos[0].Total, Is.EqualTo(6000m));
            Assert.That(r.Pagos[1].Recargo, Is.EqualTo(90m));
            Assert.That(r.Pagos[1].Total, Is.EqualTo(990m));
            Assert.That(r.Subtotal, Is.EqualTo(6900m));
            Assert.That(r.Recargo, Is.EqualTo(90m));
            Assert.That(r.Total, Is.EqualTo(6990m), "no 7.590: el 10% no se aplica a toda la compra");
        }

        [Test]
        public void Calcular_ConUnSoloMedio_EsIgualQueElCobroDeSiempre()
        {
            ResultadoPagos r = CalculadoraPagos.Calcular(1000m, new[] { Pago(Debito, 1000m, 5m) });

            Assert.That(r.Pagos.Single().Recargo, Is.EqualTo(50m));
            Assert.That(r.Total, Is.EqualTo(1050m));
            Assert.That(r.IdMetodoPrincipal, Is.EqualTo(Debito));
        }

        [Test]
        public void Calcular_UnMedioConDescuento_RestaSoloSobreSuParte()
        {
            ResultadoPagos r = CalculadoraPagos.Calcular(300m, new[] { Pago(Efectivo, 200m, -10m), Pago(Debito, 100m, 0m) });

            Assert.That(r.Pagos[0].Recargo, Is.EqualTo(-20m));
            Assert.That(r.Pagos[0].Total, Is.EqualTo(180m));
            Assert.That(r.Total, Is.EqualTo(280m));
        }

        [Test]
        public void Calcular_CadaParteCumpleTotalIgualBaseMasRecargo_YElTotalEsLaSumaDeLasPartes()
        {
            ResultadoPagos r = CalculadoraPagos.Calcular(1000.01m, new[]
            {
                Pago(Efectivo, 333.33m, 0m), Pago(MercadoPago, 333.33m, 10m), Pago(Uala, 333.35m, 7m)
            });

            foreach (PagoVenta p in r.Pagos)
                Assert.That(p.Total, Is.EqualTo(p.MontoBase + p.Recargo), p.Metodo);

            Assert.That(r.Total, Is.EqualTo(r.Pagos.Sum(p => p.Total)));
            Assert.That(r.Recargo, Is.EqualTo(r.Pagos.Sum(p => p.Recargo)));
            Assert.That(r.Pagos.Sum(p => p.MontoBase), Is.EqualTo(r.Subtotal));
        }

        [Test]
        public void Calcular_ConservaElOrdenDeCargaYElPorcentajeDeCadaMedio()
        {
            ResultadoPagos r = CalculadoraPagos.Calcular(100m, new[] { Pago(Uala, 40m, 7m, "Ualá"), Pago(Efectivo, 60m, 0m, "Efectivo") });

            Assert.That(r.Pagos.Select(p => p.Orden), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(r.Pagos.Select(p => p.Metodo), Is.EqualTo(new[] { "Ualá", "Efectivo" }));
            Assert.That(r.Pagos[0].Porcentaje, Is.EqualTo(7m));
            Assert.That(r.Pagos.All(p => !p.EsHistorica), Is.True);
        }

        // ---------- Redondeo ----------

        [TestCase(33.33, 7, 2.33)]       // 2,3331
        [TestCase(0.05, 10, 0.01)]       // 0,005: la mitad va hacia arriba (como SQL Server)
        [TestCase(10.10, -5, -0.51)]     // -0,505: la mitad se aleja del cero también en descuentos
        [TestCase(12.34, 3, 0.37)]       // 0,3702
        [TestCase(999.99, 0, 0)]
        public void Recargo_SeRedondeaPorParteADosDecimales(decimal montoBase, decimal porcentaje, decimal esperado)
        {
            Assert.That(CalculadoraPagos.Recargo(montoBase, porcentaje), Is.EqualTo(esperado));
        }

        [Test]
        public void Calcular_ElRedondeoEsPorParteYNoSePierdenCentavos()
        {
            // 33,33 con Ualá (+7%) => 2,3331 -> 2,33 ; 0,01 en efectivo. Total cobrado: 33,34 + 2,33 = 35,67.
            ResultadoPagos r = CalculadoraPagos.Calcular(33.34m, new[] { Pago(Uala, 33.33m, 7m), Pago(Efectivo, 0.01m, 0m) });

            Assert.That(r.Pagos[0].Recargo, Is.EqualTo(2.33m));
            Assert.That(r.Total, Is.EqualTo(35.67m));
        }

        [Test]
        public void Calcular_ElMismoMedioCargadoDosVeces_SeSumaAntesDeCalcularElRecargo()
        {
            // 0,05 + 0,05 con +10%: sobre 0,10 el recargo es 0,01 (por separado serían 0,01 + 0,01 = 0,02).
            ResultadoPagos r = CalculadoraPagos.Calcular(1.10m, new[]
            {
                Pago(MercadoPago, 0.05m, 10m), Pago(Efectivo, 1.00m, 0m), Pago(MercadoPago, 0.05m, 10m)
            });

            Assert.That(r.Pagos.Count, Is.EqualTo(2), "una sola parte por medio");
            PagoVenta mp = r.Pagos.Single(p => p.IdMetodo == MercadoPago);
            Assert.That(mp.Orden, Is.EqualTo(1), "conserva el lugar en que apareció el medio por primera vez");
            Assert.That(mp.MontoBase, Is.EqualTo(0.10m));
            Assert.That(mp.Recargo, Is.EqualTo(0.01m));
        }

        [Test]
        public void Redondear_UsaMitadHaciaArriba()
        {
            Assert.That(CalculadoraPagos.Redondear(2.345m), Is.EqualTo(2.35m));
            Assert.That(CalculadoraPagos.Redondear(-2.345m), Is.EqualTo(-2.35m));
            Assert.That(CalculadoraPagos.Redondear(2.344m), Is.EqualTo(2.34m));
        }

        // ---------- Medio principal (el que queda en Ventas.id_metodo) ----------

        [Test]
        public void Calcular_ElMedioPrincipalEsElDeMayorImporteCobrado()
        {
            ResultadoPagos r = CalculadoraPagos.Calcular(1000m, new[] { Pago(Efectivo, 300m, 0m), Pago(Debito, 700m, 5m) });

            Assert.That(r.IdMetodoPrincipal, Is.EqualTo(Debito));
        }

        [Test]
        public void Calcular_AIgualPorcionGanaElDeMayorTotalPorElRecargo()
        {
            // 500 y 500 de la compra, pero con Mercado Pago se cobran 550: es el de mayor importe.
            ResultadoPagos r = CalculadoraPagos.Calcular(1000m, new[] { Pago(Efectivo, 500m, 0m), Pago(MercadoPago, 500m, 10m) });

            Assert.That(r.IdMetodoPrincipal, Is.EqualTo(MercadoPago));
        }

        [Test]
        public void Calcular_AIgualImporteGanaElPrimeroQueSeCargo()
        {
            ResultadoPagos r = CalculadoraPagos.Calcular(1000m, new[] { Pago(Debito, 500m, 0m), Pago(Efectivo, 500m, 0m) });

            Assert.That(r.IdMetodoPrincipal, Is.EqualTo(Debito));
        }

        // ---------- Validaciones ----------

        [Test]
        public void Calcular_SinListaDePagos_LanzaArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => CalculadoraPagos.Calcular(100m, null));
        }

        [Test]
        public void Calcular_SinNingunPago_LanzaArgumentException()
        {
            Assert.Throws<ArgumentException>(() => CalculadoraPagos.Calcular(100m, new PagoSolicitado[0]));
        }

        [Test]
        public void Calcular_ConUnaParteNula_LanzaArgumentException()
        {
            Assert.Throws<ArgumentException>(() => CalculadoraPagos.Calcular(100m, new[] { Pago(Efectivo, 100m, 0m), null }));
        }

        [TestCase(0)]
        [TestCase(-50)]
        public void Calcular_UnaParteEnCeroONegativa_LanzaArgumentException(decimal monto)
        {
            var ex = Assert.Throws<ArgumentException>(() =>
                CalculadoraPagos.Calcular(100m, new[] { Pago(Efectivo, 100m - monto, 0m), Pago(Debito, monto, 5m) }));

            Assert.That(ex.Message, Does.Contain("mayor a cero"));
        }

        [Test]
        public void Calcular_ConMasDeDosDecimales_LanzaArgumentException()
        {
            var ex = Assert.Throws<ArgumentException>(() =>
                CalculadoraPagos.Calcular(100m, new[] { Pago(Efectivo, 99.995m, 0m), Pago(Debito, 0.005m, 0m) }));

            Assert.That(ex.Message, Does.Contain("2 decimales"));
        }

        [Test]
        public void Calcular_SiLasPartesNoLleganAlSubtotal_AvisaCuantoFalta()
        {
            var ex = Assert.Throws<ArgumentException>(() =>
                CalculadoraPagos.Calcular(1000m, new[] { Pago(Efectivo, 600m, 0m), Pago(Debito, 300m, 5m) }));

            Assert.That(ex.Message, Does.Contain("Faltan asignar").And.Contain("100"));
        }

        [Test]
        public void Calcular_SiLasPartesSuperanElSubtotal_AvisaCuantoSobra()
        {
            var ex = Assert.Throws<ArgumentException>(() =>
                CalculadoraPagos.Calcular(1000m, new[] { Pago(Efectivo, 600m, 0m), Pago(Debito, 450m, 5m) }));

            Assert.That(ex.Message, Does.Contain("de más").And.Contain("50"));
        }

        [Test]
        public void Calcular_ElSubtotalSeComparaRedondeadoADosDecimales()
        {
            // El subtotal de la venta puede venir con más decimales (precios de la base); se compara ya redondeado.
            ResultadoPagos r = CalculadoraPagos.Calcular(100.004m, new[] { Pago(Efectivo, 100m, 0m) });

            Assert.That(r.Subtotal, Is.EqualTo(100m));
        }

        // ---------- Saldo restante ----------

        [Test]
        public void SaldoRestante_DescuentaLoAsignadoYNuncaEsNegativo()
        {
            Assert.That(CalculadoraPagos.SaldoRestante(1000m, new[] { 300m, 200m }), Is.EqualTo(500m));
            Assert.That(CalculadoraPagos.SaldoRestante(1000m, new[] { 1000m }), Is.EqualTo(0m));
            Assert.That(CalculadoraPagos.SaldoRestante(1000m, new[] { 1200m }), Is.EqualTo(0m));
            Assert.That(CalculadoraPagos.SaldoRestante(1000m, null), Is.EqualTo(1000m));
        }

        [Test]
        public void Partes_SinPagos_DevuelveListaVacia()
        {
            Assert.That(CalculadoraPagos.Partes(null), Is.Empty);
            Assert.That(CalculadoraPagos.Partes(new PagoSolicitado[0]), Is.Empty);
        }

        // ---------- Parte única (cobro de siempre, con el total ya calculado) ----------

        [Test]
        public void ParteUnica_RedondeaElTotalYElRecargoEsLaDiferencia()
        {
            // Subtotal 99,99 con 5%: el cobro de siempre calcula 104,9895 => se guarda 104,99.
            PagoVenta p = CalculadoraPagos.ParteUnica(Debito, "Débito", 5m, 99.99m, 104.9895m);

            Assert.That(p.Orden, Is.EqualTo(1));
            Assert.That(p.MontoBase, Is.EqualTo(99.99m));
            Assert.That(p.Total, Is.EqualTo(104.99m));
            Assert.That(p.Recargo, Is.EqualTo(5.00m));
            Assert.That(p.Total, Is.EqualTo(p.MontoBase + p.Recargo));
        }

        // ---------- Nombres para ticket e historial ----------

        [Test]
        public void PagoVenta_DescripcionYNombresDeMedios()
        {
            var pagos = new List<PagoVenta>
            {
                new PagoVenta { Orden = 2, Metodo = "Mercado Pago", Porcentaje = 10m },
                new PagoVenta { Orden = 1, Metodo = "Efectivo", Porcentaje = 0m },
                new PagoVenta { Orden = 3, Metodo = "Débito", Porcentaje = -2.5m }
            };

            Assert.That(pagos[0].Descripcion, Is.EqualTo("Mercado Pago (+10%)"));
            Assert.That(pagos[1].Descripcion, Is.EqualTo("Efectivo"));
            Assert.That(pagos[2].Descripcion, Is.EqualTo("Débito (-2,5%)").Or.EqualTo("Débito (-2.5%)"));
            Assert.That(PagoVenta.NombresDeMedios(pagos), Is.EqualTo("Efectivo + Mercado Pago + Débito"));
            Assert.That(PagoVenta.NombresDeMedios(null), Is.EqualTo(string.Empty));
        }
    }
}
