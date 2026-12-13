using System.Globalization;
using System.Threading;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz.Infraestructura;

namespace POS.Pruebas.Unitarias
{
    // Los números de las pantallas se leen siempre igual, sin importar la configuración regional de Windows.
    // Antes, en español, "10.50" se leía como 1050 (el punto es separador de miles en esa cultura).
    [TestFixture]
    [NUnit.Framework.Category("Unitaria")]
    public class LectorNumericoTests
    {
        private CultureInfo _culturaOriginal;

        [SetUp]
        public void PonerCulturaEspanola()
        {
            _culturaOriginal = Thread.CurrentThread.CurrentCulture;
            Thread.CurrentThread.CurrentCulture = new CultureInfo("es-AR");
        }

        [TearDown]
        public void RestaurarCultura()
        {
            Thread.CurrentThread.CurrentCulture = _culturaOriginal;
        }

        [TestCase("10", 10)]
        [TestCase("10,50", 10.5)]
        [TestCase("10.50", 10.5)]            // este caso se leía como 1050 con la cultura de Windows
        [TestCase("  7,25  ", 7.25)]
        [TestCase("0,5", 0.5)]
        [TestCase(",5", 0.5)]
        [TestCase("-3,5", -3.5)]
        [TestCase("1.250,50", 1250.5)]
        [TestCase("1,250.50", 1250.5)]
        [TestCase("1.250.000", 1250000)]
        [TestCase("1,250,000", 1250000)]
        public void TryDecimal_LeeBienLosFormatosValidos(string texto, double esperado)
        {
            Assert.That(LectorNumerico.TryDecimal(texto, out decimal valor), Is.True, texto);
            Assert.That(valor, Is.EqualTo((decimal)esperado), texto);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("abc")]
        [TestCase("12abc")]
        [TestCase("1,2,3")]
        [TestCase("1.2.3")]
        [TestCase("1.25.000")]       // el grupo de miles no tiene 3 dígitos
        [TestCase("12e3")]
        [TestCase("$ 100")]
        [TestCase(".")]
        [TestCase("--5")]
        [TestCase("1 000")]
        public void TryDecimal_RechazaLoQueNoEsUnNumero(string texto)
        {
            Assert.That(LectorNumerico.TryDecimal(texto, out _), Is.False);
        }

        [Test]
        public void TryDecimal_DaLoMismoConCualquierCulturaDeWindows()
        {
            foreach (string cultura in new[] { "es-AR", "en-US", "de-DE", "fr-FR" })
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(cultura);

                Assert.That(LectorNumerico.TryDecimal("10.50", out decimal a), Is.True, cultura);
                Assert.That(a, Is.EqualTo(10.5m), cultura);
                Assert.That(LectorNumerico.TryDecimal("10,50", out decimal b), Is.True, cultura);
                Assert.That(b, Is.EqualTo(10.5m), cultura);
            }
        }

        [Test]
        public void TryMonto_ExigeMayorACero()
        {
            Assert.That(LectorNumerico.TryMonto("0", out _), Is.False);
            Assert.That(LectorNumerico.TryMonto("0,00", out _), Is.False);
            Assert.That(LectorNumerico.TryMonto("-5", out _), Is.False);
            Assert.That(LectorNumerico.TryMonto("0,01", out decimal centavo), Is.True);
            Assert.That(centavo, Is.EqualTo(0.01m));
        }

        [Test]
        public void TryMonto_RechazaImportesExagerados()
        {
            Assert.That(LectorNumerico.TryMonto("1000000000000", out decimal tope), Is.True);
            Assert.That(tope, Is.EqualTo(LectorNumerico.MontoMaximo));
            Assert.That(LectorNumerico.TryMonto("1000000000000,01", out _), Is.False);
            Assert.That(LectorNumerico.TryMonto("99999999999999999999", out _), Is.False);
        }

        [Test]
        public void TryMontoOCero_AceptaCeroPeroNoNegativos()
        {
            Assert.That(LectorNumerico.TryMontoOCero("0", out decimal cero), Is.True);
            Assert.That(cero, Is.EqualTo(0m));
            Assert.That(LectorNumerico.TryMontoOCero("15,5", out _), Is.True);
            Assert.That(LectorNumerico.TryMontoOCero("-1", out _), Is.False);
            Assert.That(LectorNumerico.TryMontoOCero("", out _), Is.False);
        }

        [TestCase("0", 0)]
        [TestCase("25", 25)]
        [TestCase(" 7 ", 7)]
        [TestCase("2147483647", int.MaxValue)]
        public void TryEntero_LeeEnterosValidos(string texto, int esperado)
        {
            Assert.That(LectorNumerico.TryEntero(texto, out int valor), Is.True);
            Assert.That(valor, Is.EqualTo(esperado));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("-1")]
        [TestCase("+1")]
        [TestCase("1,5")]
        [TestCase("1.000")]
        [TestCase("12a")]
        [TestCase("2147483648")]         // un dígito más que int.MaxValue: antes rompía con OverflowException
        [TestCase("99999999999")]
        public void TryEntero_RechazaTodoLoQueNoSeaUnEnteroSinSigno(string texto)
        {
            Assert.That(LectorNumerico.TryEntero(texto, out _), Is.False);
        }
    }
}
