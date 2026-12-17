using System;
using System.Collections.Generic;
using System.Linq;
using Dominio;
using Negocio_.Calculos;
using NUnit.Framework;

namespace POS.Pruebas.Unitarias
{
    // La carga del pago mixto en "Cobrar venta" (F2), sin pantalla ni base de datos.
    [TestFixture]
    [Category("Unitaria")]
    public class SesionPagoMixtoTests
    {
        private static List<Metodo_de_pago> Medios()
        {
            return new List<Metodo_de_pago>
            {
                new Metodo_de_pago { id = 2, MetodoPago = "Efectivo", porcentaje = 0m },
                new Metodo_de_pago { id = 4, MetodoPago = "Mercado Pago", porcentaje = 10m },
                new Metodo_de_pago { id = 5, MetodoPago = "Crédito", porcentaje = 10m },
                new Metodo_de_pago { id = 6, MetodoPago = "Débito", porcentaje = 5m }
            };
        }

        private static SesionPagoMixto Sesion(decimal subtotal = 6900m, string medioInicial = "Efectivo")
        {
            return new SesionPagoMixto(subtotal, Medios(), medioInicial);
        }

        // ---------- Inicio ----------

        [Test]
        public void AlAbrir_TodoElSubtotalEstaPendienteYNoSePuedeFinalizar()
        {
            SesionPagoMixto s = Sesion();

            Assert.That(s.Subtotal, Is.EqualTo(6900m));
            Assert.That(s.Saldo, Is.EqualTo(6900m));
            Assert.That(s.CantidadDeLineas, Is.EqualTo(0));
            Assert.That(s.TotalCobrado, Is.EqualTo(0m));
            Assert.That(s.Completa, Is.False);
        }

        [Test]
        public void AlAbrir_QuedaElegidoElMedioQueEstabaEnElCobro()
        {
            Assert.That(Sesion(medioInicial: "Débito").MedioActual.MetodoPago, Is.EqualTo("Débito"));
            Assert.That(Sesion(medioInicial: "mercado pago").MedioActual.MetodoPago, Is.EqualTo("Mercado Pago"), "sin importar mayúsculas");
        }

        [Test]
        public void AlAbrir_ConUnMedioInicialQueNoExiste_EligeElPrimero()
        {
            Assert.That(Sesion(medioInicial: "FIADO").MedioActual.MetodoPago, Is.EqualTo("Efectivo"));
            Assert.That(Sesion(medioInicial: null).MedioActual.MetodoPago, Is.EqualTo("Efectivo"));
        }

        [Test]
        public void Constructor_ValidaMediosYSubtotal()
        {
            Assert.Throws<ArgumentNullException>(() => new SesionPagoMixto(100m, null));
            Assert.Throws<ArgumentException>(() => new SesionPagoMixto(100m, new List<Metodo_de_pago>()));
            Assert.Throws<ArgumentException>(() => new SesionPagoMixto(100m, new List<Metodo_de_pago> { null }));
            Assert.Throws<ArgumentException>(() => new SesionPagoMixto(0m, Medios()));
            Assert.Throws<ArgumentException>(() => new SesionPagoMixto(-10m, Medios()));
            Assert.Throws<ArgumentException>(() => new SesionPagoMixto(0.004m, Medios()), "redondeado a 2 decimales es cero");
        }

        // ---------- Agregar ----------

        [Test]
        public void Agregar_BajaElSaldoYPasaAlProximoMedioSinUsar()
        {
            SesionPagoMixto s = Sesion();

            Assert.That(s.Agregar(6000m), Is.Null);

            Assert.That(s.Saldo, Is.EqualTo(900m));
            Assert.That(s.CantidadDeLineas, Is.EqualTo(1));
            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo("Mercado Pago"));
            Assert.That(s.Completa, Is.False);
        }

        [Test]
        public void Agregar_HastaSaldoCero_CompletaElPagoConElRecargoSoloEnSuParte()
        {
            SesionPagoMixto s = Sesion();
            s.Agregar(6000m);
            s.Agregar(900m);       // Mercado Pago, el medio sugerido

            Assert.That(s.Completa, Is.True);
            Assert.That(s.Saldo, Is.EqualTo(0m));
            Assert.That(s.RecargoTotal, Is.EqualTo(90m));
            Assert.That(s.TotalCobrado, Is.EqualTo(6990m));
            Assert.That(s.Lineas.Select(l => l.Metodo), Is.EqualTo(new[] { "Efectivo", "Mercado Pago" }));
        }

        [Test]
        public void Agregar_ConElSaldoCompleto_NoMueveElMedioElegido()
        {
            SesionPagoMixto s = Sesion(1000m, "Débito");

            Assert.That(s.Agregar(1000m), Is.Null);

            Assert.That(s.Completa, Is.True);
            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo("Débito"));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(0.004)]
        public void Agregar_MontoCeroONegativo_NoAgregaYExplicaPorQue(decimal monto)
        {
            SesionPagoMixto s = Sesion();

            Assert.That(s.Agregar(monto), Does.Contain("mayor a cero"));
            Assert.That(s.CantidadDeLineas, Is.EqualTo(0));
        }

        [Test]
        public void Agregar_MasQueElSaldo_NoAgregaYMuestraElSaldo()
        {
            SesionPagoMixto s = Sesion(1000m);
            s.Agregar(600m);

            string problema = s.Agregar(500m);

            Assert.That(problema, Does.Contain("supera el saldo").And.Contain("400"));
            Assert.That(s.Saldo, Is.EqualTo(400m));
        }

        [Test]
        public void Agregar_ConTodoRepartido_AvisaQueSeFinalizaConEnter()
        {
            SesionPagoMixto s = Sesion(1000m);
            s.Agregar(1000m);

            Assert.That(s.Agregar(1m), Does.Contain("Enter para finalizar"));
            Assert.That(s.CantidadDeLineas, Is.EqualTo(1));
        }

        [Test]
        public void Agregar_RedondeaElMontoADosDecimales()
        {
            SesionPagoMixto s = Sesion(100m);
            s.Agregar(33.335m);

            Assert.That(s.Lineas.Single().MontoBase, Is.EqualTo(33.34m));
            Assert.That(s.Saldo, Is.EqualTo(66.66m));
        }

        [Test]
        public void Agregar_ElMismoMedioDosVeces_QuedaUnaSolaLinea()
        {
            SesionPagoMixto s = Sesion(1000m);
            s.Agregar(300m);              // Efectivo; pasa a Mercado Pago
            s.MoverMedio(-1);             // vuelve a Efectivo
            s.Agregar(200m);

            Assert.That(s.CantidadDeLineas, Is.EqualTo(1));
            Assert.That(s.Lineas.Single().MontoBase, Is.EqualTo(500m));
            Assert.That(s.Saldo, Is.EqualTo(500m));
        }

        [Test]
        public void Agregar_SaltaLosMediosYaUsadosAlSugerirElProximo()
        {
            SesionPagoMixto s = Sesion(1000m, "Mercado Pago");
            s.Agregar(100m);              // Mercado Pago -> Crédito
            s.MoverMedio(-2);             // Efectivo
            s.Agregar(100m);              // Efectivo -> el próximo sin usar es Crédito (Mercado Pago ya está)

            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo("Crédito"));
        }

        // ---------- Elegir el medio ----------

        [Test]
        public void MoverMedio_NoDaLaVueltaYAvisaSiCambio()
        {
            SesionPagoMixto s = Sesion();

            Assert.That(s.MoverMedio(-1), Is.False, "ya está en el primero");
            Assert.That(s.MoverMedio(+1), Is.True);
            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo("Mercado Pago"));
            Assert.That(s.MoverMedio(+10), Is.True);
            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo("Débito"));
            Assert.That(s.MoverMedio(+1), Is.False, "ya está en el último");
        }

        [TestCase("m", "Mercado Pago")]
        [TestCase("MERC", "Mercado Pago")]
        [TestCase("cre", "Crédito")]           // sin tilde
        [TestCase("Déb", "Débito")]            // con tilde
        [TestCase("  efe  ", "Efectivo")]
        public void ElegirPorTexto_BuscaPorElPrincipioDelNombre(string texto, string esperado)
        {
            SesionPagoMixto s = Sesion(medioInicial: "Débito");

            Assert.That(s.ElegirPorTexto(texto), Is.True);
            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo(esperado));
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("zzz")]
        [TestCase("pago")]                    // está en el medio del nombre, no al principio
        public void ElegirPorTexto_SinCoincidencia_NoCambiaElMedio(string texto)
        {
            SesionPagoMixto s = Sesion(medioInicial: "Débito");

            Assert.That(s.ElegirPorTexto(texto), Is.False);
            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo("Débito"));
        }

        // ---------- Quitar ----------

        [Test]
        public void QuitarUltima_DevuelveElSaldoYVuelveAElegirEseMedio()
        {
            SesionPagoMixto s = Sesion();
            s.Agregar(6000m);
            s.Agregar(900m);

            Assert.That(s.QuitarUltima(), Is.True);

            Assert.That(s.Saldo, Is.EqualTo(900m));
            Assert.That(s.Completa, Is.False);
            Assert.That(s.MedioActual.MetodoPago, Is.EqualTo("Mercado Pago"));
        }

        [Test]
        public void QuitarUltima_SinLineas_DevuelveFalse()
        {
            Assert.That(Sesion().QuitarUltima(), Is.False);
        }

        // ---------- Vista previa y guardado ----------

        [Test]
        public void Previsualizar_MuestraElRecargoDelMedioElegidoSinAgregarNada()
        {
            SesionPagoMixto s = Sesion(medioInicial: "Débito");

            PagoVenta previa = s.Previsualizar(1000m);

            Assert.That(previa.Metodo, Is.EqualTo("Débito"));
            Assert.That(previa.Recargo, Is.EqualTo(50m));
            Assert.That(previa.Total, Is.EqualTo(1050m));
            Assert.That(s.CantidadDeLineas, Is.EqualTo(0));
        }

        [Test]
        public void ParaGuardar_DevuelveCadaLineaCargadaComoCopia()
        {
            SesionPagoMixto s = Sesion();
            s.Agregar(6000m);
            s.Agregar(900m);

            List<PagoSolicitado> pedido = s.ParaGuardar();
            pedido[0].MontoBase = 1m;     // modificar la copia no cambia la sesión

            Assert.That(pedido.Select(p => p.IdMetodo), Is.EqualTo(new[] { 2, 4 }));
            Assert.That(pedido[1].MontoBase, Is.EqualTo(900m));
            Assert.That(pedido[1].Porcentaje, Is.EqualTo(10m));
            Assert.That(s.Saldo, Is.EqualTo(0m));
            Assert.That(CalculadoraPagos.Calcular(s.Subtotal, s.ParaGuardar()).Total, Is.EqualTo(s.TotalCobrado),
                        "lo que se guarda cobra lo mismo que se mostró");
        }
    }
}
