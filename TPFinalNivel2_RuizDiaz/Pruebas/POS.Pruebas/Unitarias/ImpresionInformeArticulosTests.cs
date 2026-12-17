using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using Dominio;
using NUnit.Framework;
using TPFinalNivel2_RuizDiaz.Informes;

namespace POS.Pruebas.Unitarias
{
    // Impresión del "Informe de artículos": se dibuja sobre un bitmap del tamaño de una hoja A4 (sin impresora).
    [TestFixture]
    [Category("Unitaria")]
    public class ImpresionInformeArticulosTests
    {
        private static readonly DateTime Ahora = new DateTime(2026, 12, 16, 18, 30, 0);

        private static List<ArticuloVendido> Articulos(int cantidad)
        {
            return Enumerable.Range(1, cantidad)
                .Select(i => new ArticuloVendido { Codigo = "C" + i, Nombre = "Artículo " + i, Descripcion = "desc", CantidadVendida = i, StockActual = 5 - i })
                .ToList();
        }

        // Imprime todas las hojas (como lo hace PrintDocument) y devuelve cuántas salieron.
        private static int ImprimirTodo(ImpresionInformeArticulos impresion)
        {
            var hoja = new Rectangle(0, 0, 827, 1169);                     // A4 en centésimas de pulgada
            var margenes = new Rectangle(50, 50, 727, 1069);
            impresion.Reiniciar();
            using (var bmp = new Bitmap(827, 1169))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.PageUnit = GraphicsUnit.Display;
                for (int hojas = 1; hojas <= 50; hojas++)
                {
                    var e = new PrintPageEventArgs(g, margenes, hoja, new PageSettings());
                    impresion.DibujarPagina(e);
                    if (!e.HasMorePages)
                        return hojas;
                }
            }
            Assert.Fail("la impresión no termina nunca");
            return -1;
        }

        [Test]
        public void PocosArticulos_UnaSolaHoja()
        {
            var impresion = new ImpresionInformeArticulos(Articulos(5), Ahora.AddHours(-24), Ahora, Ahora);
            Assert.That(ImprimirTodo(impresion), Is.EqualTo(1));
            Assert.That(impresion.FilasImpresas, Is.EqualTo(5));
        }

        [Test]
        public void MuchosArticulos_VariasHojas_SinPerderNinguno()
        {
            var impresion = new ImpresionInformeArticulos(Articulos(150), Ahora.AddHours(-24), Ahora, Ahora);
            Assert.That(ImprimirTodo(impresion), Is.GreaterThan(1));
            Assert.That(impresion.FilasImpresas, Is.EqualTo(150));
        }

        [Test]
        public void ImprimirDosVeces_ArrancaDeCero()
        {
            // La vista previa dibuja las hojas y "Imprimir" las vuelve a dibujar.
            var impresion = new ImpresionInformeArticulos(Articulos(150), Ahora.AddHours(-24), Ahora, Ahora);
            int primera = ImprimirTodo(impresion);
            Assert.That(ImprimirTodo(impresion), Is.EqualTo(primera));
            Assert.That(impresion.FilasImpresas, Is.EqualTo(150));
        }

        [Test]
        public void FirmaDelResponsable_OcupaLoQueDiceSuAlto()
        {
            // El informe reserva Alto() antes de dibujar la firma: si no coincidieran, la firma podría pisar el pie de página.
            using (var bmp = new Bitmap(827, 1169))
            using (Graphics g = Graphics.FromImage(bmp))
            using (var fuente = new Font("Arial", 12))
            {
                float alto = FirmaResponsable.Alto(g, fuente);
                float fin = FirmaResponsable.Dibujar(g, 60, 100, 700, fuente);
                Assert.That(fin - 100, Is.EqualTo(alto).Within(0.5f));
                Assert.That(alto, Is.GreaterThan(60f), "tiene que quedar lugar para firmar");
            }
        }

        [TestCase(38)]
        [TestCase(40)]
        [TestCase(42)]
        public void FilasQueLlenanLaHoja_TotalesYFirmaPasanALaSiguiente_SinPerderFilas(int cantidad)
        {
            var impresion = new ImpresionInformeArticulos(Articulos(cantidad), Ahora.AddHours(-24), Ahora, Ahora);
            Assert.That(ImprimirTodo(impresion), Is.GreaterThanOrEqualTo(1));
            Assert.That(impresion.FilasImpresas, Is.EqualTo(cantidad));
        }

        [Test]
        public void SinArticulos_UnaHojaConAviso()
        {
            Assert.That(ImprimirTodo(new ImpresionInformeArticulos(new List<ArticuloVendido>(), Ahora.AddHours(-24), Ahora, Ahora)), Is.EqualTo(1));
        }
    }
}
